using NUnit.Framework;
using Sightless.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Sightless.Tests.Area1
{
    /// <summary>LD-02 spec G: clear in the middle, darker to the corners, an ellipse of the screen's shape.</summary>
    public class VisionVignetteTests
    {
        private const float CLEAR = 0.55f;
        private const float EDGE = 0.6f;
        private const float EPS = 1e-4f;

        [Test]
        public void Darkness_IsZeroInsideTheClearRadius_AndTheEdgeValueInTheCorners()
        {
            Assert.AreEqual(0f, VisionVignette.DarknessAt(0f, 0f, CLEAR, EDGE));
            Assert.AreEqual(0f, VisionVignette.DarknessAt(CLEAR, 0f, CLEAR, EDGE), EPS);
            Assert.AreEqual(0f, VisionVignette.DarknessAt(0f, -CLEAR, CLEAR, EDGE), EPS, "same share of the height");
            Assert.AreEqual(EDGE, VisionVignette.DarknessAt(1f, 1f, CLEAR, EDGE), EPS);
            Assert.AreEqual(EDGE, VisionVignette.DarknessAt(-1f, 1f, CLEAR, EDGE), EPS);
        }

        [Test]
        public void Darkness_OnlyGrowsOutward_HalfwayAtTheMiddleOfTheRamp()
        {
            float last = 0f;
            for (float r = 0f; r <= 1f; r += 0.05f)
            {
                float d = VisionVignette.DarknessAt(r, r, CLEAR, EDGE);
                Assert.GreaterOrEqual(d, last);
                last = d;
            }
            float middle = (CLEAR + Mathf.Sqrt(2f)) * 0.5f;
            Assert.AreEqual(EDGE * 0.5f, VisionVignette.DarknessAt(middle, 0f, CLEAR, EDGE), EPS);
        }

        [Test]
        public void Component_DrawsAVoidTexture_ClearInTheMiddle_AndNeverBlocksClicks()
        {
            var go = new GameObject("Vignette", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            try
            {
                var vignette = go.AddComponent<VisionVignette>();
                Assert.AreEqual(CLEAR, vignette.ClearRadius, EPS);
                Assert.AreEqual(EDGE, vignette.EdgeAlpha, EPS);

                vignette.Rebuild();

                var image = go.GetComponent<RawImage>();
                var texture = (Texture2D)image.texture;
                Color32 middle = texture.GetPixel(texture.width / 2, texture.height / 2);
                Color32 corner = texture.GetPixel(0, 0);
                Assert.AreEqual(0, middle.a);
                Assert.Greater(corner.a, 150);
                Assert.AreEqual(HudPalette.Void.b, corner.b);
                Assert.IsFalse(image.raycastTarget);
                Object.DestroyImmediate(texture);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
