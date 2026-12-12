using NUnit.Framework;
using Sightless.Enemies;
using UnityEngine;

namespace Sightless.Tests.Enemies
{
    /// <summary>
    /// ART-05: an enemy's body holds full alpha while its Death clip plays, fades linearly to 0 over ~2 s, then switches
    /// off. A new death starts it again at full alpha.
    /// </summary>
    public class CorpseFadeTests
    {
        private const float HOLD = 0.5f;   // Death 5 frames at 10 fps
        private const float FADE = 2f;
        private const float T0 = 100f;

        private GameObject _go;
        private CorpseFade _fade;
        private SpriteRenderer _sprite;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("body");
            _sprite = _go.AddComponent<SpriteRenderer>();
            _fade = _go.AddComponent<CorpseFade>();
            _fade.Configure(HOLD, FADE);
            _fade.Begin(T0);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_go);

        [TestCase(0f, 1f)]
        [TestCase(0.49f, 1f)]
        [TestCase(0.5f, 1f)]
        [TestCase(1.5f, 0.5f)]
        [TestCase(2.5f, 0f)]
        [TestCase(9f, 0f)]
        public void AlphaAt_HoldsThenFadesLinearly(float elapsed, float alpha)
        {
            Assert.AreEqual(alpha, CorpseFade.AlphaAt(elapsed, HOLD, FADE), 1e-5f);
        }

        [Test]
        public void ZeroFade_DropsToZeroAfterTheHold()
        {
            Assert.AreEqual(1f, CorpseFade.AlphaAt(0.4f, HOLD, 0f));
            Assert.AreEqual(0f, CorpseFade.AlphaAt(0.5f, HOLD, 0f));
        }

        [Test]
        public void DuringDeathClip_FullAlphaAndActive()
        {
            _fade.Step(T0 + 0.4f);

            Assert.AreEqual(1f, _sprite.color.a, 1e-5f);
            Assert.IsTrue(_go.activeSelf);
        }

        [Test]
        public void MidFade_HalfAlphaAndActive()
        {
            _fade.Step(T0 + HOLD + FADE / 2);

            Assert.AreEqual(0.5f, _sprite.color.a, 1e-4f);
            Assert.IsTrue(_go.activeSelf);
        }

        [Test]
        public void AfterFade_SwitchedOff()
        {
            _fade.Step(T0 + HOLD + FADE + 0.01f);

            Assert.AreEqual(0f, _sprite.color.a, 1e-5f);
            Assert.IsFalse(_go.activeSelf);
        }

        [Test]
        public void NewDeath_StartsAgainAtFullAlpha()
        {
            _fade.Step(T0 + HOLD + FADE / 2);

            _fade.Begin(T0 + 10f);
            _fade.Step(T0 + 10.1f);

            Assert.AreEqual(1f, _sprite.color.a, 1e-5f);
        }
    }
}
