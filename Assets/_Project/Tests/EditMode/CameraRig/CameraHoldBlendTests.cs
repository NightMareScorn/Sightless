using NUnit.Framework;
using Sightless.CameraRig;

namespace Sightless.Tests.CameraRig
{
    /// <summary>LD-01 spec D: the arena camera hold eases in and out over 0.35 s with a smoothstep; a cut snaps it.</summary>
    public class CameraHoldBlendTests
    {
        private const float BLEND = 0.35f;
        private const float EPS = 1e-4f;

        [Test]
        public void Hold_ReachesOne_After035Seconds_NotBefore()
        {
            var b = new CameraHoldBlend(BLEND);
            b.Hold();

            b.Step(0.2f);
            Assert.Less(b.Weight, 1f);
            Assert.Greater(b.Weight, 0f);
            b.Step(0.15f);
            Assert.AreEqual(1f, b.Weight, EPS);
        }

        [Test]
        public void Weight_IsASmoothstep_HalfAtHalfTime_SlowAtTheEnds()
        {
            var b = new CameraHoldBlend(BLEND);
            b.Hold();

            b.Step(BLEND * 0.5f);
            Assert.AreEqual(0.5f, b.Weight, EPS);
            Assert.AreEqual(0.028f, CameraHoldBlend.Smooth(0.1f), EPS, "slow start");
            Assert.AreEqual(0.972f, CameraHoldBlend.Smooth(0.9f), EPS, "slow end");
        }

        [Test]
        public void Release_EasesBackToZero_OverTheSameTime()
        {
            var b = new CameraHoldBlend(BLEND);
            b.Hold();
            b.Step(1f);

            b.Release();
            b.Step(0.1f);
            Assert.Greater(b.Weight, 0.5f);
            b.Step(0.25f);
            Assert.AreEqual(0f, b.Weight, EPS);
        }

        [Test]
        public void ReleaseMidway_GoesBackFromWhereItWas()
        {
            var b = new CameraHoldBlend(BLEND);
            b.Hold();
            b.Step(0.1f);
            float p = b.Progress;

            b.Release();
            b.Step(0.05f);

            Assert.AreEqual(p - 0.05f / BLEND, b.Progress, EPS, "no jump");
        }

        [Test]
        public void Snap_JumpsToTheEnd()
        {
            var b = new CameraHoldBlend(BLEND);
            b.Hold();
            b.Snap();
            Assert.AreEqual(1f, b.Weight);

            b.Release();
            b.Snap();
            Assert.AreEqual(0f, b.Weight);
        }

        [Test]
        public void NotHeld_StaysAtZero()
        {
            var b = new CameraHoldBlend(BLEND);
            b.Step(1f);
            Assert.AreEqual(0f, b.Weight);
            Assert.IsFalse(b.IsHeld);
        }
    }
}
