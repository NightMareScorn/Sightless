using System;
using NUnit.Framework;
using Sightless.Input.Diagnostics;

namespace Sightless.Tests.Input
{
    /// <summary>DEV-04: Δ against the nearest metronome tick (latency probe).</summary>
    public class MetronomeMathTests
    {
        private const double TOLERANCE = 1e-9;
        private const double FIRST_TICK = 10.0;
        private const double PERIOD = 0.5; // 120 BPM

        [Test]
        public void PeriodFromBpm_120_IsHalfSecond()
        {
            Assert.AreEqual(0.5, MetronomeMath.PeriodFromBpm(120.0), TOLERANCE);
        }

        [Test]
        public void PeriodFromBpm_Zero_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => MetronomeMath.PeriodFromBpm(0.0));
        }

        [Test]
        public void DeltaToNearestTick_ExactlyOnTick_IsZero()
        {
            double delta = MetronomeMath.DeltaToNearestTick(11.5, FIRST_TICK, PERIOD);

            Assert.AreEqual(0.0, delta, TOLERANCE);
        }

        [Test]
        public void DeltaToNearestTick_LatePress_IsPositive()
        {
            double delta = MetronomeMath.DeltaToNearestTick(11.53, FIRST_TICK, PERIOD);

            Assert.AreEqual(0.03, delta, TOLERANCE);
        }

        [Test]
        public void DeltaToNearestTick_EarlyPress_IsNegative()
        {
            double delta = MetronomeMath.DeltaToNearestTick(11.46, FIRST_TICK, PERIOD);

            Assert.AreEqual(-0.04, delta, TOLERANCE);
        }

        [Test]
        public void DeltaToNearestTick_PastHalfPeriod_SnapsToNextTick()
        {
            double delta = MetronomeMath.DeltaToNearestTick(11.26, FIRST_TICK, PERIOD);

            Assert.AreEqual(-0.24, delta, TOLERANCE);
        }

        [Test]
        public void NearestTickIndex_BeforeFirstTick_IsNegative()
        {
            long k = MetronomeMath.NearestTickIndex(9.4, FIRST_TICK, PERIOD);

            Assert.AreEqual(-1L, k);
        }

        [Test]
        public void FirstTickIndexAtOrAfter_BetweenTicks_ReturnsNextTick()
        {
            long k = MetronomeMath.FirstTickIndexAtOrAfter(11.3, FIRST_TICK, PERIOD);

            Assert.AreEqual(3L, k);
        }

        [Test]
        public void FirstTickIndexAtOrAfter_BeforeFirstTick_IsZero()
        {
            long k = MetronomeMath.FirstTickIndexAtOrAfter(2.0, FIRST_TICK, PERIOD);

            Assert.AreEqual(0L, k);
        }

        [Test]
        public void TickTime_Index4_IsFirstPlusFourPeriods()
        {
            Assert.AreEqual(12.0, MetronomeMath.TickTime(4, FIRST_TICK, PERIOD), TOLERANCE);
        }
    }
}
