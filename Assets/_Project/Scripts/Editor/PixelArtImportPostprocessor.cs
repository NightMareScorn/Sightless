using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace Sightless.EditorTools
{
    /// <summary>
    /// Import settings for every PNG under Assets/_Project/Art/ (art bible §8): Sprite,
    /// 32 PPU, Point filter, no compression, no mipmaps, Clamp, Full Rect, Read/Write off.
    /// Sheets are sliced into uniform cells chosen by the file prefix:
    /// <c>chr_</c>/<c>enm_</c> 64 px and <c>boss_</c> 96 px with pivot Bottom, <c>tile_</c> 32 px with
    /// pivot Center. <c>prop_</c>/<c>vfx_</c> sheets (ART-05) are cut into 32 px wide frames as tall as the image, pivot
    /// Center except <c>vfx_fire_loop</c> (Bottom, so the flame sits on the ground) and <c>vfx_slash_*</c> (ART-14: 48 x 64
    /// frames, pivot Left Center). A texture that is exactly one cell, or
    /// whose width is not a whole number of cells (prop_beam_burnt.png, 95x12), stays Single (e.g. the approved
    /// chr_disciple_idle.png and the DEV-02 tile_greybox.png), so existing references keep working.
    /// Slicing uses the Sprite Editor data provider API (<c>TextureImporter.spritesheet</c> is
    /// deprecated); sprites are named <c>&lt;file&gt;_&lt;i&gt;</c>, row-major from the top-left, and
    /// keep their sprite IDs across reimports so animation clips and tiles stay linked. In a <c>tile_</c> sheet a fully
    /// transparent cell gets no sprite (ART-06 props sheet); the other cells keep their index in the name.
    /// <c>bg_</c> (ART-08 parallax backgrounds) is the exception: 16 PPU (one background pixel is two game pixels), always
    /// Single, pivot Bottom, Wrap Repeat.
    /// </summary>
    public sealed class PixelArtImportPostprocessor : AssetPostprocessor
    {
        private const string ART_ROOT = "Assets/_Project/Art/";
        private const int PPU = 32;
        private const string BACKGROUND_PREFIX = "bg_";
        private const int BACKGROUND_PPU = 16;

        private readonly struct SheetRule
        {
            public readonly string Prefix;
            public readonly int CellWidth;
            /// <summary>Cell height in px; 0 means the full image height (one row of frames).</summary>
            public readonly int CellHeight;
            public readonly SpriteAlignment Alignment;

            public SheetRule(string prefix, int cell, SpriteAlignment alignment) : this(prefix, cell, cell, alignment) { }

            public SheetRule(string prefix, int cellWidth, int cellHeight, SpriteAlignment alignment)
            {
                Prefix = prefix;
                CellWidth = cellWidth;
                CellHeight = cellHeight;
                Alignment = alignment;
            }

            public int HeightFor(int imageHeight) => CellHeight > 0 ? CellHeight : imageHeight;
        }

        private static readonly SheetRule[] RULES =
        {
            new SheetRule("chr_", 64, SpriteAlignment.BottomCenter),
            new SheetRule("enm_", 64, SpriteAlignment.BottomCenter),
            new SheetRule("boss_", 96, SpriteAlignment.BottomCenter),
            new SheetRule("tile_", 32, SpriteAlignment.Center),
            // First match wins, so the specific file comes before its prefix.
            new SheetRule("vfx_fire_loop", 32, 0, SpriteAlignment.BottomCenter),
            // ART-14: the Strike slash is one reach box (1.5 x 2 u) per frame, pivot on the player's side of it.
            new SheetRule("vfx_slash_", 48, 64, SpriteAlignment.LeftCenter),
            new SheetRule("vfx_", 32, 0, SpriteAlignment.Center),
            new SheetRule("prop_", 32, 0, SpriteAlignment.Center),
        };

        /// <summary>Bump when the rules change so Unity reimports the affected textures.</summary>
        public override uint GetVersion() => 4;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ART_ROOT, StringComparison.Ordinal)) return;
            if (!assetPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) return;
            string file = Path.GetFileNameWithoutExtension(assetPath);
            if (file == "palette") return; // colour reference, not game art

            bool background = file.StartsWith(BACKGROUND_PREFIX, StringComparison.Ordinal);
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spritePixelsPerUnit = background ? BACKGROUND_PPU : PPU;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.wrapMode = background ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.sRGBTexture = true;
            importer.isReadable = false;
            importer.alphaIsTransparency = true;

            SheetRule? rule = FindRule(file);
            int width = 0, height = 0;
            bool sized = TryReadPngSize(assetPath, out width, out height);
            int cellW = rule.HasValue ? rule.Value.CellWidth : 0;
            int cellH = rule.HasValue && sized ? rule.Value.HeightFor(height) : 0;
            bool multiple = rule.HasValue && sized
                            && (width > cellW || height > cellH)
                            && width % cellW == 0 && height % cellH == 0;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteMode = (int)(multiple ? SpriteImportMode.Multiple : SpriteImportMode.Single);
            if (rule.HasValue && !multiple) settings.spriteAlignment = (int)rule.Value.Alignment;
            if (background) settings.spriteAlignment = (int)SpriteAlignment.BottomCenter;
            importer.SetTextureSettings(settings);

            if (multiple)
            {
                bool[] empty = rule.Value.Prefix == "tile_" ? EmptyCells(assetPath, cellW) : null;
                Slice(importer, file, width, height, cellW, cellH, rule.Value.Alignment, empty);
            }
        }

        private static SheetRule? FindRule(string file)
        {
            foreach (SheetRule r in RULES)
                if (file.StartsWith(r.Prefix, StringComparison.Ordinal)) return r;
            return null;
        }

        private static void Slice(TextureImporter importer, string file, int width, int height, int cellW, int cellH,
                                  SpriteAlignment alignment, bool[] empty)
        {
            var factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();

            Dictionary<string, SpriteRect> existing = provider.GetSpriteRects()
                .GroupBy(r => r.name).ToDictionary(g => g.Key, g => g.First());

            int cols = width / cellW, rows = height / cellH;
            bool changed = false;
            Vector2 pivot = alignment == SpriteAlignment.BottomCenter ? new Vector2(0.5f, 0f)
                : alignment == SpriteAlignment.LeftCenter ? new Vector2(0f, 0.5f) : new Vector2(0.5f, 0.5f);
            var rects = new List<SpriteRect>(cols * rows);
            for (int row = 0; row < rows; row++)
            for (int col = 0; col < cols; col++)
            {
                if (empty != null && empty[row * cols + col]) continue;
                string name = $"{file}_{row * cols + col}";
                var rect = new Rect(col * cellW, height - (row + 1) * cellH, cellW, cellH);
                if (!existing.TryGetValue(name, out SpriteRect sr))
                {
                    sr = new SpriteRect { name = name, spriteID = GUID.Generate() };
                    changed = true;
                }
                if (sr.rect != rect || sr.alignment != alignment || sr.pivot != pivot) changed = true;
                sr.rect = rect;
                sr.alignment = alignment;
                sr.pivot = pivot;
                sr.border = Vector4.zero;
                rects.Add(sr);
            }

            if (existing.Count != rects.Count) changed = true;
            if (!changed) return;

            provider.SetSpriteRects(rects.ToArray());
            var names = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            names?.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)).ToList());
            provider.Apply();
        }

        /// <summary>
        /// Which cells (row-major from the top-left) of the PNG at <paramref name="path"/> are fully transparent; null when it
        /// cannot be decoded (then every cell is sliced).
        /// </summary>
        private static bool[] EmptyCells(string path, int cell)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!tex.LoadImage(File.ReadAllBytes(path))) return null;
                int cols = tex.width / cell, rows = tex.height / cell;
                Color32[] px = tex.GetPixels32();
                var empty = new bool[cols * rows];
                for (int row = 0; row < rows; row++)
                for (int col = 0; col < cols; col++)
                {
                    bool clear = true;
                    // Texture rows start at the bottom; sheet rows at the top.
                    int y0 = tex.height - (row + 1) * cell;
                    for (int y = y0; y < y0 + cell && clear; y++)
                    for (int x = col * cell; x < (col + 1) * cell; x++)
                        if (px[y * tex.width + x].a != 0) { clear = false; break; }
                    empty[row * cols + col] = clear;
                }
                return empty;
            }
            catch (IOException)
            {
                return null;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        /// <summary>Reads width and height from the PNG IHDR chunk (bytes 16-23, big-endian).</summary>
        private static bool TryReadPngSize(string path, out int width, out int height)
        {
            width = height = 0;
            try
            {
                using var stream = File.OpenRead(path);
                var header = new byte[24];
                if (stream.Read(header, 0, 24) != 24 || header[0] != 0x89 || header[1] != (byte)'P') return false;
                width = (header[16] << 24) | (header[17] << 16) | (header[18] << 8) | header[19];
                height = (header[20] << 24) | (header[21] << 16) | (header[22] << 8) | header[23];
                return width > 0 && height > 0;
            }
            catch (IOException)
            {
                return false;
            }
        }
    }
}
