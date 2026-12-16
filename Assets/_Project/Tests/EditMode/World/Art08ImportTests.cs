using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.World
{
    /// <summary>
    /// ART-08: the Area 1 backgrounds import at 16 PPU (one background pixel is two game pixels), Single, pivot Bottom, Wrap
    /// Repeat; their bottom row is the Night of the solid blocks drawn under them, so replacing an image cannot show a seam.
    /// The spikes and props keep the pivot of the placeholders they replace (Center), 32 PPU.
    /// </summary>
    public class Art08ImportTests
    {
        private const string ART = "Assets/_Project/Art/";
        private const string FAR = ART + "Backgrounds/Area1/bg_area1_far.png";
        private const string MID = ART + "Backgrounds/Area1/bg_area1_mid.png";
        private static readonly Color32 NIGHT = new Color32(0x1b, 0x1a, 0x26, 0xff);
        private static readonly Vector2 BOTTOM = new Vector2(0.5f, 0f);
        private static readonly Vector2 CENTER = new Vector2(0.5f, 0.5f);

        private static void AssertSheet(string path, int frames, Vector2 size, Vector2 pivot01, float ppu,
            TextureWrapMode wrap)
        {
            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
            Assert.AreEqual(frames, sprites.Length, $"{path} frames");
            foreach (Sprite s in sprites)
            {
                Assert.AreEqual(size, s.rect.size, $"{s.name} size");
                Assert.AreEqual(ppu, s.pixelsPerUnit, $"{s.name} PPU");
                Assert.AreEqual(pivot01, s.pivot / s.rect.size, $"{s.name} pivot");
            }

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            Assert.AreEqual(SpriteMeshType.FullRect, settings.spriteMeshType, $"{path} mesh");
            Assert.AreEqual(FilterMode.Point, importer.filterMode, $"{path} filter");
            Assert.AreEqual(TextureImporterCompression.Uncompressed, importer.textureCompression, $"{path} compression");
            Assert.IsFalse(importer.mipmapEnabled, $"{path} mipmaps");
            Assert.IsTrue(importer.alphaIsTransparency, $"{path} alpha");
            Assert.AreEqual(wrap, importer.wrapMode, $"{path} wrap");
        }

        [TestCase(FAR, 320)]
        [TestCase(MID, 278)]
        public void Background_IsOneSprite_At16Ppu_StandingOnItsBottom_Repeating(string path, int width) =>
            AssertSheet(path, 1, new Vector2(width, 180f), BOTTOM, 16f, TextureWrapMode.Repeat);

        [Test]
        public void Spikes_AreOneCenterTile() =>
            AssertSheet(ART + "Tiles/Area1/tile_spikes.png", 1, new Vector2(32f, 32f), CENTER, 32f, TextureWrapMode.Clamp);

        [TestCase("prop_shrine", 2, 64)]
        [TestCase("prop_shortcut_door", 2, 96)]
        [TestCase("prop_teapot", 1, 32)]
        public void Prop_IsSlicedInto32PxFrames_PivotCenter(string file, int frames, int height) =>
            AssertSheet($"{ART}Props/Area1/{file}.png", frames, new Vector2(32f, height), CENTER, 32f, TextureWrapMode.Clamp);

        [TestCase(FAR)]
        [TestCase(MID)]
        public void Background_BottomRow_IsTheNightOfTheBlockUnderIt(string path)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Assert.IsTrue(tex.LoadImage(File.ReadAllBytes(path)));
                Color32[] px = tex.GetPixels32(); // the first row is the bottom one
                for (int x = 0; x < tex.width; x++) Assert.AreEqual(NIGHT, px[x], $"{path} x={x}");
            }
            finally
            {
                Object.DestroyImmediate(tex);
            }
        }
    }
}
