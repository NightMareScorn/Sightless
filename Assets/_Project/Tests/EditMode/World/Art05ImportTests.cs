using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.World
{
    /// <summary>
    /// ART-05: every new sheet is sliced by <c>PixelArtImportPostprocessor</c> into the expected frame count and size, with
    /// the pivot of its prefix (chr_/enm_ 64 px Bottom; vfx_ 32 px wide, as tall as the image, Center, vfx_fire_loop
    /// Bottom; prop_beam_burnt one Center sprite), 32 PPU.
    /// </summary>
    public class Art05ImportTests
    {
        private const string ART = "Assets/_Project/Art/";
        private static readonly string[] ENEMY_ACTIONS =
            { "idle", "walk", "tell", "attack", "recovery", "hurt", "stagger", "death" };
        private static readonly int[] ENEMY_FRAMES = { 4, 6, 3, 3, 2, 2, 3, 5 };

        private static Sprite[] Sprites(string path)
        {
            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
            Assert.IsNotEmpty(sprites, $"{path} has no sprites");
            return sprites;
        }

        private static void AssertSheet(string path, int frames, Vector2 size, Vector2 pivot01)
        {
            Sprite[] sprites = Sprites(path);
            Assert.AreEqual(frames, sprites.Length, $"{path} frames");
            foreach (Sprite s in sprites)
            {
                Assert.AreEqual(size, s.rect.size, $"{s.name} size");
                Assert.AreEqual(32f, s.pixelsPerUnit, $"{s.name} PPU");
                Assert.AreEqual(pivot01, s.pivot / s.rect.size, $"{s.name} pivot");
            }
        }

        private static readonly Vector2 BOTTOM = new Vector2(0.5f, 0f);
        private static readonly Vector2 CENTER = new Vector2(0.5f, 0.5f);
        private static readonly Vector2 CELL64 = new Vector2(64f, 64f);

        [TestCase("idle", 4), TestCase("talk", 2), TestCase("pushed", 2), TestCase("walk", 6), TestCase("fall", 4),
         TestCase("palm", 6)]
        public void Elder_SheetsSliced(string action, int frames) =>
            AssertSheet($"{ART}Characters/Elder/chr_elder_{action}.png", frames, CELL64, BOTTOM);

        [TestCase("idle", 4), TestCase("talk", 2)]
        public void Master_SheetsSliced(string action, int frames) =>
            AssertSheet($"{ART}Characters/Master/chr_master_{action}.png", frames, CELL64, BOTTOM);

        [TestCase("Saber", "saber"), TestCase("Spear", "spear"), TestCase("Dart", "dart")]
        public void Enemy_SheetsSliced(string folder, string name)
        {
            for (int i = 0; i < ENEMY_ACTIONS.Length; i++)
                AssertSheet($"{ART}Enemies/{folder}/enm_{name}_{ENEMY_ACTIONS[i]}.png", ENEMY_FRAMES[i], CELL64, BOTTOM);
        }

        [Test]
        public void PrologueVfx_SheetsSliced()
        {
            AssertSheet($"{ART}VFX/Prologue/vfx_fire_loop.png", 4, new Vector2(32f, 64f), BOTTOM);
            AssertSheet($"{ART}VFX/Prologue/vfx_dart_flight.png", 2, new Vector2(32f, 32f), CENTER);
            AssertSheet($"{ART}VFX/Prologue/vfx_embers_fall.png", 4, new Vector2(32f, 32f), CENTER);
        }

        [Test]
        public void BurntBeam_IsOneCenterSprite() =>
            AssertSheet($"{ART}Props/Prologue/prop_beam_burnt.png", 1, new Vector2(95f, 12f), CENTER);
    }
}
