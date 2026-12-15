using System.Reflection;
using NUnit.Framework;
using Sightless.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Sightless.Tests.UI
{
    /// <summary>
    /// DEV-14: the screen fade shows its Image whenever the darkness is above 0, with the alpha that makes the screen look
    /// that dark. In Linear color space (this project) the blend is in linear light, so alpha = darkness looked only about
    /// 30 % dark at 0.5 (the half-black evidence image that was not half black).
    /// </summary>
    public class ScreenFaderTests
    {
        private GameObject _go;
        private ScreenFader _fader;
        private Image _image;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("Screen fade", typeof(RectTransform));
            _image = _go.AddComponent<Image>();
            _image.enabled = false;
            _fader = _go.AddComponent<ScreenFader>();
            var so = new SerializedObject(_fader);
            so.FindProperty("image").objectReferenceValue = _image;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_go);

        [TestCase(0.25f)]
        [TestCase(0.5f)]
        [TestCase(1f)]
        public void DarknessAboveZero_GammaSpace_ImageOn_AlphaIsTheDarkness(float darkness)
        {
            _fader.Apply(darkness, linearColorSpace: false);

            Assert.IsTrue(_image.enabled);
            Assert.AreEqual(darkness, _image.color.a, 1e-5f);
            Assert.AreEqual(Color.black.r, _image.color.r);
        }

        [TestCase(0.25f)]
        [TestCase(0.5f)]
        [TestCase(1f)]
        public void DarknessAboveZero_LinearSpace_ImageOn_AlphaMakesTheScreenThatDark(float darkness)
        {
            _fader.Apply(darkness, linearColorSpace: true);

            Assert.IsTrue(_image.enabled);
            float a = _image.color.a;
            Assert.AreEqual(ScreenFader.AlphaFor(darkness, true), a, 1e-5f);
            foreach (float grey in new[] { 0.26f, 0.5f, 1f }) // the floor, a mid grey, white (sRGB)
            {
                // Black over the pixel at alpha a, blended in linear light, back to sRGB.
                float shown = Mathf.LinearToGammaSpace(Mathf.GammaToLinearSpace(grey) * (1f - a));
                Assert.AreEqual(grey * (1f - darkness), shown, 0.03f, $"sRGB {grey} under darkness {darkness}");
            }
        }

        [Test]
        public void HalfDark_LinearSpace_IsNotAlphaHalf()
        {
            Assert.Greater(ScreenFader.AlphaFor(0.5f, true), 0.75f, "alpha 0.5 only looks about 30 % dark in linear");
        }

        [Test]
        public void DarknessZero_ImageOff()
        {
            _fader.Apply(0.5f, true);
            _fader.Apply(0f, true);

            Assert.IsFalse(_image.enabled);
            Assert.AreEqual(0f, _fader.Darkness);
        }

        [Test]
        public void LateUpdate_WithASource_DrawsItForThisProjectsColorSpace()
        {
            _fader.AddSource(() => 0.5f);

            typeof(ScreenFader).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_fader, null);

            Assert.IsTrue(_image.enabled);
            Assert.AreEqual(0.5f, _fader.Darkness, 1e-5f);
            Assert.AreEqual(ScreenFader.AlphaFor(0.5f, QualitySettings.activeColorSpace == ColorSpace.Linear),
                _image.color.a, 1e-5f);
        }
    }
}
