using System.Linq;
using NUnit.Framework;
using Sightless.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Sightless.Tests.Area1
{
    /// <summary>LD-02 spec G: clear in the middle, darker to the corners, an ellipse of the screen's shape.</summary>
    public class VisionVignetteTests
    {
        private const float CLEAR = 0.45f;
        private const float EDGE = 0.8f;
        private const float EPS = 1e-4f;
        private static readonly Color32 NIGHT = new Color32(0x1b, 0x1a, 0x26, 0xff);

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
        public void Component_GivesTheShaderItsValues_AndNeverBlocksClicks()
        {
            GameObject go = Make(out VisionVignette vignette, withShader: true);
            try
            {
                Assert.AreEqual(CLEAR, vignette.ClearRadius, EPS);
                Assert.AreEqual(EDGE, vignette.EdgeAlpha, EPS);

                vignette.Rebuild();

                var image = go.GetComponent<RawImage>();
                Assert.IsTrue(image.enabled);
                Assert.IsFalse(image.raycastTarget);
                Assert.AreEqual(CLEAR, image.material.GetFloat("_ClearRadius"), EPS);
                Assert.AreEqual(EDGE, image.material.GetFloat("_EdgeAlpha"), EPS);
                Assert.AreEqual(HudPalette.Void, (Color32)image.material.GetColor("_Color"));
                Object.DestroyImmediate(image.material);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Component_WithoutItsShader_IsOff_NotAWhiteScreen()
        {
            GameObject go = Make(out VisionVignette vignette, withShader: false);
            try
            {
                vignette.Rebuild();
                Assert.IsFalse(go.GetComponent<RawImage>().enabled);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Shader_OverNight_LooksAsDarkAsTheCurve_AndHasNoRings()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("needs a graphics device");
            const int W = 640, H = 360;
            Color32 night = NIGHT;
            Color32[] px = Draw(night, W, H);

            Assert.AreEqual(night, px[H / 2 * W + W / 2], "clear in the middle");
            foreach (int x in new[] { 0, W / 8, W / 4, W / 2 })
            {
                // The mean of a small patch: the noise evens out.
                float mean = 0f;
                for (int y = 0; y < 8; y++) for (int i = 0; i < 8; i++) mean += px[y * W + x + i].b / 64f;
                float d = VisionVignette.DarknessAt((x + 4f) / W * 2f - 1f, 4f / H * 2f - 1f, CLEAR, EDGE);
                float a = ScreenFader.AlphaFor(d, QualitySettings.activeColorSpace == ColorSpace.Linear);
                float expected = Over(HudPalette.Void.b, night.b, a);
                Assert.AreEqual(expected, mean, 1.5f, $"x {x}");
            }
            // Rings are long runs of one colour along the ramp.
            int run = 1, longest = 1;
            for (int x = (int)(W * 0.8f); x < W; x++)
            {
                run = px[H / 2 * W + x].Equals(px[H / 2 * W + x - 1]) ? run + 1 : 1;
                longest = Mathf.Max(longest, run);
            }
            Assert.Less(longest, 12);
        }

        [Test]
        public void Shader_OverASkyOfItsOwnColour_StaysWithinOneLevel()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("needs a graphics device");
            const int W = 640, H = 360, PATCH = 16;
            const float LEVELS = 0.75f; // blending in hardware is itself only right to about half a level this dark
            Color32 sky = HudPalette.Void;
            Color32[] px = Draw(sky, W, H);

            for (int py = 0; py + PATCH <= H; py += PATCH)
            for (int at = 0; at + PATCH <= W; at += PATCH)
            {
                Vector3 mean = Vector3.zero;
                for (int y = 0; y < PATCH; y++)
                for (int x = 0; x < PATCH; x++)
                {
                    Color32 c = px[(py + y) * W + at + x];
                    mean += new Vector3(c.r, c.g, c.b) / (PATCH * PATCH);
                }
                Vector3 off = mean - new Vector3(sky.r, sky.g, sky.b);
                Assert.Less(Mathf.Max(Mathf.Abs(off.x), Mathf.Abs(off.y), Mathf.Abs(off.z)), LEVELS, $"a ring at ({at}, {py}): {off}");
            }
        }

        private static float Over(byte source, byte under, float alpha)
        {
            if (QualitySettings.activeColorSpace != ColorSpace.Linear) return Mathf.Lerp(under, source, alpha);
            return 255f * Mathf.LinearToGammaSpace(Mathf.Lerp(Mathf.GammaToLinearSpace(under / 255f),
                Mathf.GammaToLinearSpace(source / 255f), alpha));
        }

        /// <summary>The shader at its default values over one colour, as the screen would hold it (8-bit sRGB).</summary>
        private static Color32[] Draw(Color32 under, int w, int h)
        {
            var material = new Material(LoadShader());
            material.SetColor("_Color", HudPalette.Void);
            var rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var read = new Texture2D(w, h, TextureFormat.RGBA32, false);
            RenderTexture before = RenderTexture.active;
            try
            {
                RenderTexture.active = rt;
                GL.Clear(false, true, QualitySettings.activeColorSpace == ColorSpace.Linear ? ((Color)under).linear : (Color)under);
                Graphics.Blit(Texture2D.whiteTexture, rt, material);
                RenderTexture.active = rt;
                read.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                return read.GetPixels32().Select(c => new Color32(c.r, c.g, c.b, 255)).ToArray();
            }
            finally
            {
                RenderTexture.active = before;
                Object.DestroyImmediate(read);
                Object.DestroyImmediate(material);
                rt.Release();
                Object.DestroyImmediate(rt);
            }
        }

        private static Shader LoadShader() => AssetDatabase.LoadAssetAtPath<Shader>(
            "Assets/_Project/Art/Shaders/VisionVignette.shader");

        private static GameObject Make(out VisionVignette vignette, bool withShader)
        {
            var go = new GameObject("Vignette", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            vignette = go.AddComponent<VisionVignette>();
            if (!withShader) return go;
            var so = new SerializedObject(vignette);
            so.FindProperty("shader").objectReferenceValue = LoadShader();
            so.ApplyModifiedPropertiesWithoutUndo();
            return go;
        }
    }
}
