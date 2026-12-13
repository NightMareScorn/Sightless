using NUnit.Framework;
using Sightless.Enemies;
using UnityEngine;

namespace Sightless.Tests.Enemies
{
    /// <summary>
    /// DEV-27: <see cref="SpriteTop"/> measures the top of a sprite's drawing above its pivot, from a pixel array
    /// (rows from the bottom, Unity's order). A two-frame sheet, 4 x 6 px per frame, 2 px per unit.
    /// </summary>
    public sealed class SpriteTopTests
    {
        private const int FRAME_W = 4;
        private const int FRAME_H = 6;
        private const int SHEET_W = 2 * FRAME_W;
        private const float PPU = 2f;
        private static readonly Color32 Clear = new Color32(0, 0, 0, 0);
        private static readonly Color32 Ink = new Color32(10, 10, 10, 255);

        private static Color32[] Sheet()
        {
            var pixels = new Color32[SHEET_W * FRAME_H];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Clear;
            return pixels;
        }

        private static void Set(Color32[] pixels, int x, int y, Color32 c) => pixels[y * SHEET_W + x] = c;

        private static RectInt Frame(int i) => new RectInt(i * FRAME_W, 0, FRAME_W, FRAME_H);

        [Test]
        public void TopOfTheHighestOpaquePixel_AboveABottomPivot()
        {
            Color32[] pixels = Sheet();
            Set(pixels, 1, 0, Ink); // feet
            Set(pixels, 2, 3, Ink); // head: row 3, its top edge 4 px above the bottom
            Assert.AreEqual(4f / PPU, SpriteTop.OpaqueTop(pixels, SHEET_W, Frame(0), 0f, PPU), 1e-6f);
        }

        [Test]
        public void MeasuresFromThePivot()
        {
            Color32[] pixels = Sheet();
            Set(pixels, 2, 3, Ink);
            Assert.AreEqual((4f - 1f) / PPU, SpriteTop.OpaqueTop(pixels, SHEET_W, Frame(0), 1f, PPU), 1e-6f);
        }

        [Test]
        public void ReadsOnlyItsOwnFrame()
        {
            Color32[] pixels = Sheet();
            Set(pixels, 1, 2, Ink); // frame 0: top edge 3 px
            Set(pixels, FRAME_W + 1, 5, Ink); // frame 1 reaches the top row: 6 px
            Assert.AreEqual(3f / PPU, SpriteTop.OpaqueTop(pixels, SHEET_W, Frame(0), 0f, PPU), 1e-6f);
            Assert.AreEqual(6f / PPU, SpriteTop.OpaqueTop(pixels, SHEET_W, Frame(1), 0f, PPU), 1e-6f);
        }

        [Test]
        public void FaintPixels_CountOnlyAboveTheThreshold()
        {
            Color32[] pixels = Sheet();
            Set(pixels, 1, 1, Ink);
            Set(pixels, 1, 4, new Color32(255, 255, 255, 8)); // a faint speck above the head
            Assert.AreEqual(5f / PPU, SpriteTop.OpaqueTop(pixels, SHEET_W, Frame(0), 0f, PPU), 1e-6f, "any alpha counts");
            Assert.AreEqual(2f / PPU, SpriteTop.OpaqueTop(pixels, SHEET_W, Frame(0), 0f, PPU, 8), 1e-6f);
        }

        [Test]
        public void EmptyFrame_IsZero()
        {
            Assert.AreEqual(0f, SpriteTop.OpaqueTop(Sheet(), SHEET_W, Frame(0), 0f, PPU));
        }
    }
}
