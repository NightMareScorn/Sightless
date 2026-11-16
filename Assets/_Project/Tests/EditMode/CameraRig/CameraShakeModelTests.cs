using NUnit.Framework;
using Sightless.CameraRig;
using UnityEngine;

namespace Sightless.Tests.CameraRig
{
    /// <summary>
    /// GDD 2.10 shake rules on the reference oscillation (x = cos, y = sin): whole pixels, linear
    /// decay, a new shake replaces the old one, capped per axis, scaled by the setting. Bump decays
    /// by 0.85 per frame.
    /// </summary>
    public class CameraShakeModelTests
    {
        private const float DT = 1f / 60f;
        private static readonly ShakePreset HIT = new ShakePreset(2, 0.15f);
        private static readonly ShakePreset HEAVY = new ShakePreset(3, 0.2f);
        private static readonly ShakePreset LANDING = new ShakePreset(1, 0.1f, verticalOnly: true);

        [Test]
        public void Shake_FirstFrame_IsFullAmplitudeOnX()
        {
            var m = new CameraShakeModel();
            m.Shake(HIT);

            Vector2Int o = m.Step(DT);

            Assert.AreEqual(2, o.x);                 // cos(0) × 2
            Assert.AreEqual(1, o.y);                 // sin(0.3) × 2 = 0.59 → 1
        }

        [Test]
        public void Shake_NeverExceedsItsAmplitude_AndMovesBothWays()
        {
            var m = new CameraShakeModel();
            m.Shake(HEAVY);
            int minX = 0, maxX = 0;

            while (m.IsShaking)
            {
                Vector2Int o = m.Step(DT);
                Assert.LessOrEqual(Mathf.Abs(o.x), 3);
                Assert.LessOrEqual(Mathf.Abs(o.y), 3);
                minX = Mathf.Min(minX, o.x);
                maxX = Mathf.Max(maxX, o.x);
            }

            Assert.Less(minX, 0);
            Assert.Greater(maxX, 0);
        }

        [Test]
        public void Shake_IsOverAfterItsDuration()
        {
            var m = new CameraShakeModel();
            m.Shake(HIT);

            for (int i = 0; i < 10; i++) m.Step(DT); // 0.167 s > 0.15 s

            Assert.IsFalse(m.IsShaking);
            Assert.AreEqual(Vector2Int.zero, m.Step(DT));
        }

        [Test]
        public void Shake_DecaysLinearly()
        {
            var m = new CameraShakeModel();
            m.Shake(new ShakePreset(3, 0.2f));

            for (int i = 0; i < 6; i++) m.Step(DT); // 0.1 s = half way

            Assert.AreEqual(1.5f, m.ShakeAmplitudePixels, 0.05f);
        }

        [Test]
        public void NewShake_ReplacesTheRunningOne()
        {
            var m = new CameraShakeModel();
            m.Shake(HEAVY);
            m.Step(DT);

            m.Shake(HIT);

            Assert.AreEqual(2, m.Step(DT).x);
        }

        [Test]
        public void Cap_LimitsEveryAxis()
        {
            var m = new CameraShakeModel { MaxPixels = 3 };
            m.Shake(new ShakePreset(8, 0.2f));

            Vector2Int o = m.Step(DT);

            Assert.AreEqual(3, o.x);
            Assert.LessOrEqual(Mathf.Abs(o.y), 3);
        }

        [Test]
        public void IntensityZero_NoMovement()
        {
            var m = new CameraShakeModel { Intensity = 0f };
            m.Shake(HEAVY);
            m.Bump(new Vector2(0f, -3f));

            Assert.AreEqual(Vector2Int.zero, m.Step(DT));
        }

        [Test]
        public void IntensityHalf_HalvesTheAmplitude()
        {
            var m = new CameraShakeModel { Intensity = 0.5f };
            m.Shake(HIT);

            Assert.AreEqual(1, m.Step(DT).x);
        }

        [Test]
        public void HardLanding_ShakesOnlyVertically()
        {
            var m = new CameraShakeModel();
            m.Shake(LANDING);
            bool movedY = false;

            while (m.IsShaking)
            {
                Vector2Int o = m.Step(DT);
                Assert.AreEqual(0, o.x);
                movedY |= o.y != 0;
            }

            Assert.IsTrue(movedY);
        }

        [Test]
        public void Bump_StartsAbruptly_ThenEasesBack()
        {
            var m = new CameraShakeModel();
            m.Bump(new Vector2(0f, -3f));

            Vector2Int first = m.Step(DT);       // 3 × 0.85 = 2.55 → 3 px
            int previous = Mathf.Abs(first.y);
            for (int i = 0; i < 60; i++)
            {
                int now = Mathf.Abs(m.Step(DT).y);
                Assert.LessOrEqual(now, previous);
                previous = now;
            }

            Assert.AreEqual(new Vector2Int(0, -3), first);
            Assert.AreEqual(0, previous);
        }

        [Test]
        public void BumpPlusShake_StaysUnderTheCap()
        {
            var m = new CameraShakeModel { MaxPixels = 3 };
            m.Bump(new Vector2(0f, -3f));
            m.Shake(HEAVY);

            for (int i = 0; i < 12; i++)
                Assert.LessOrEqual(Mathf.Abs(m.Step(DT).y), 3);
        }
    }
}
