using NUnit.Framework;
using Sightless.World;
using UnityEngine;

namespace Sightless.Tests.World
{
    /// <summary>ART-08 spec B: scroll factors, the repeat, the pixel grid, and the view always covered.</summary>
    public class ParallaxTests
    {
        private const float FAR_WIDTH = 20f, MID_WIDTH = 17.375f;
        private const float VIEW = 20f;
        private const float PIXEL = 1f / 32f;

        private static void AssertOnGrid(float v) => Assert.AreEqual(Mathf.Round(v * 32f), v * 32f, 1e-3f, $"{v} on 1/32 u");

        [TestCase(0f, 0f)]
        [TestCase(1f, 100f)]
        [TestCase(0.9f, 90f)]
        [TestCase(0.65f, 65f)]
        public void LayerX_NoRepeat_IsScrollTimesTheCameraWay(float scroll, float expected) =>
            Assert.AreEqual(expected, ParallaxMath.LayerX(100f, 0f, scroll, 0f), 1e-4f);

        [TestCase(0f, -2f)]
        [TestCase(1f, -14f)]
        [TestCase(0.95f, -13.4f)]
        [TestCase(0.85f, -12.2f)]
        public void LayerY_IsTheBaseAtTheReference_ThenScrolls(float scroll, float expectedTwelveLower)
        {
            Assert.AreEqual(-2f, ParallaxMath.LayerY(4.625f, -2f, 4.625f, scroll), 1e-4f);
            Assert.AreEqual(expectedTwelveLower, ParallaxMath.LayerY(-7.375f, -2f, 4.625f, scroll), PIXEL * 0.5f + 1e-4f);
        }

        [TestCase(0f, 0f)]
        [TestCase(5f, 5f)]
        [TestCase(17.375f, 0f)]
        [TestCase(18.375f, 1f)]
        [TestCase(-1f, 16.375f)]
        [TestCase(-17.375f, 0f)]
        public void WrapOffset_KnownValues(float value, float expected) =>
            Assert.AreEqual(expected, ParallaxMath.WrapOffset(value, MID_WIDTH), 1e-4f);

        [TestCase(FAR_WIDTH)]
        [TestCase(MID_WIDTH)]
        public void WrapOffset_IsAlwaysInsideOneImage(float width)
        {
            for (float v = -100f; v < 500f; v += 0.137f)
            {
                float o = ParallaxMath.WrapOffset(v, width);
                Assert.GreaterOrEqual(o, 0f, $"{v}");
                Assert.Less(o, width, $"{v}");
            }
            Assert.AreEqual(0f, ParallaxMath.WrapOffset(-1e-7f, width), "rounding never gives the width itself");
        }

        [TestCase(0.01f, 0f)]
        [TestCase(0.02f, 0.03125f)]
        [TestCase(-0.02f, -0.03125f)]
        [TestCase(3.5f, 3.5f)]
        public void Snap_GoesToTheNearestGamePixel(float value, float expected) =>
            Assert.AreEqual(expected, ParallaxMath.Snap(value), 1e-6f);

        [Test]
        public void TiledWidth_IsWholeImages_TheViewPlusOneOnEachSide()
        {
            Assert.AreEqual(60f, ParallaxMath.TiledWidth(VIEW, FAR_WIDTH), 1e-4f);
            Assert.AreEqual(69.5f, ParallaxMath.TiledWidth(VIEW, MID_WIDTH), 1e-4f);
        }

        [TestCase(0.9f, FAR_WIDTH)]
        [TestCase(0.65f, MID_WIDTH)]
        public void LayerX_AlongTheWholeArea_CoversTheView_OnTheGrid_AndNeverJumpsThePicture(float scroll, float width)
        {
            float half = ParallaxMath.TiledWidth(VIEW, width) * 0.5f;
            float previous = float.NaN;
            for (int px = -50 * 32; px <= 450 * 32; px++)
            {
                float cam = px * PIXEL;
                float x = ParallaxMath.LayerX(cam, 0f, scroll, width);
                AssertOnGrid(x);
                Assert.LessOrEqual(x - half, cam - VIEW * 0.5f, $"left edge at {cam}");
                Assert.GreaterOrEqual(x + half, cam + VIEW * 0.5f, $"right edge at {cam}");

                // The picture moves 0 or 1 game pixel per camera pixel, across a repeat too.
                if (!float.IsNaN(previous))
                {
                    float step = ParallaxMath.WrapOffset(x - previous + PIXEL * 0.5f, width) - PIXEL * 0.5f;
                    Assert.That(step, Is.EqualTo(0f).Within(1e-3f).Or.EqualTo(PIXEL).Within(1e-3f), $"step at {cam}");
                }
                previous = x;
            }
        }

        [Test]
        public void Layer_Apply_MeasuresHeightsFromItsParent()
        {
            var root = new GameObject("Background");
            try
            {
                root.transform.position = new Vector3(0f, 9f, 0f); // the main floor at y 9
                var go = new GameObject("Layer");
                go.transform.SetParent(root.transform, false);
                var layer = go.AddComponent<ParallaxLayer>();
                layer.Configure(null, new Vector2(0.5f, 0.5f), -1f, 4f);

                layer.Apply(new Vector2(10f, 13f));
                Assert.AreEqual(new Vector3(5f, 8f, 0f), go.transform.position);
                layer.Apply(new Vector2(10f, 11f));
                Assert.AreEqual(new Vector3(5f, 7f, 0f), go.transform.position);
                Assert.AreEqual(new Vector3(0f, 9f, 0f), root.transform.position);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
