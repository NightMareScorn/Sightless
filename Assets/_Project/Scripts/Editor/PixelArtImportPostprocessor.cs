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
    /// pivot Center. A texture that is exactly one cell stays Single (e.g. the approved
    /// chr_disciple_idle.png and the DEV-02 tile_greybox.png), so existing references keep working.
    /// Slicing uses the Sprite Editor data provider API (<c>TextureImporter.spritesheet</c> is
    /// deprecated); sprites are named <c>&lt;file&gt;_&lt;i&gt;</c>, row-major from the top-left, and
    /// keep their sprite IDs across reimports so animation clips and tiles stay linked.
    /// </summary>
    public sealed class PixelArtImportPostprocessor : AssetPostprocessor
    {
        private const string ART_ROOT = "Assets/_Project/Art/";
        private const int PPU = 32;

        private readonly struct SheetRule
        {
            public readonly string Prefix;
            public readonly int Cell;
            public readonly SpriteAlignment Alignment;

            public SheetRule(string prefix, int cell, SpriteAlignment alignment)
            {
                Prefix = prefix;
                Cell = cell;
                Alignment = alignment;
            }
        }

        private static readonly SheetRule[] RULES =
        {
            new SheetRule("chr_", 64, SpriteAlignment.BottomCenter),
            new SheetRule("enm_", 64, SpriteAlignment.BottomCenter),
            new SheetRule("boss_", 96, SpriteAlignment.BottomCenter),
            new SheetRule("tile_", 32, SpriteAlignment.Center),
        };

        /// <summary>Bump when the rules change so Unity reimports the affected textures.</summary>
        public override uint GetVersion() => 1;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ART_ROOT, StringComparison.Ordinal)) return;
            if (!assetPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) return;
            string file = Path.GetFileNameWithoutExtension(assetPath);
            if (file == "palette") return; // colour reference, not game art

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spritePixelsPerUnit = PPU;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.sRGBTexture = true;
            importer.isReadable = false;
            importer.alphaIsTransparency = true;

            SheetRule? rule = FindRule(file);
            int width = 0, height = 0;
            bool sized = TryReadPngSize(assetPath, out width, out height);
            bool multiple = rule.HasValue && sized
                            && (width > rule.Value.Cell || height > rule.Value.Cell)
                            && width % rule.Value.Cell == 0 && height % rule.Value.Cell == 0;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteMode = (int)(multiple ? SpriteImportMode.Multiple : SpriteImportMode.Single);
            if (rule.HasValue && !multiple) settings.spriteAlignment = (int)rule.Value.Alignment;
            importer.SetTextureSettings(settings);

            if (multiple) Slice(importer, file, width, height, rule.Value);
        }

        private static SheetRule? FindRule(string file)
        {
            foreach (SheetRule r in RULES)
                if (file.StartsWith(r.Prefix, StringComparison.Ordinal)) return r;
            return null;
        }

        private static void Slice(TextureImporter importer, string file, int width, int height, SheetRule rule)
        {
            var factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();

            Dictionary<string, SpriteRect> existing = provider.GetSpriteRects()
                .GroupBy(r => r.name).ToDictionary(g => g.Key, g => g.First());

            int cols = width / rule.Cell, rows = height / rule.Cell;
            Vector2 pivot = rule.Alignment == SpriteAlignment.BottomCenter ? new Vector2(0.5f, 0f) : new Vector2(0.5f, 0.5f);
            var rects = new List<SpriteRect>(cols * rows);
            bool changed = existing.Count != cols * rows;
            for (int row = 0; row < rows; row++)
            for (int col = 0; col < cols; col++)
            {
                string name = $"{file}_{row * cols + col}";
                var rect = new Rect(col * rule.Cell, height - (row + 1) * rule.Cell, rule.Cell, rule.Cell);
                if (!existing.TryGetValue(name, out SpriteRect sr))
                {
                    sr = new SpriteRect { name = name, spriteID = GUID.Generate() };
                    changed = true;
                }
                if (sr.rect != rect || sr.alignment != rule.Alignment || sr.pivot != pivot) changed = true;
                sr.rect = rect;
                sr.alignment = rule.Alignment;
                sr.pivot = pivot;
                sr.border = Vector4.zero;
                rects.Add(sr);
            }

            if (!changed) return;

            provider.SetSpriteRects(rects.ToArray());
            var names = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            names?.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)).ToList());
            provider.Apply();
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
