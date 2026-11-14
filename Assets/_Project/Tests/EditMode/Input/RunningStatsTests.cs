using System;
using NUnit.Framework;
using Sightless.Input.Diagnostics;

namespace Sightless.Tests.Input
{
    /// <summary>DEV-04: running mean / SD shown by the latency probe.</summary>
    public class RunningStatsTests
    {
        private const double TOLERANCE = 1e-9;
        private static readonly double[] KNOWN_SET = { 2, 4, 4, 4, 5, 5, 7, 9 }; // mean 5, sum of squares 32

        [Test]
        public void Empty_AllZero()
        {
            var stats = new RunningStats();

            Assert.AreEqual(0, stats.Count);
            Assert.AreEqual(0.0, stats.Mean, TOLERANCE);
            Assert.AreEqual(0.0, stats.StdDev, TOLERANCE);
        }

        [Test]
        public void Add_SingleValue_MeanIsValueAndStdDevZero()
        {
            var stats = new RunningStats();

            stats.Add(-12.5);

            Assert.AreEqual(-12.5, stats.Mean, TOLERANCE);
            Assert.AreEqual(0.0, stats.StdDev, TOLERANCE);
            Assert.AreEqual(-12.5, stats.Min, TOLERANCE);
            Assert.AreEqual(-12.5, stats.Max, TOLERANCE);
        }

        [Test]
        public void Add_KnownSet_MatchesSampleMeanAndStdDev()
        {
            var stats = new RunningStats();

            foreach (double v in KNOWN_SET) stats.Add(v);

            Assert.AreEqual(8, stats.Count);
            Assert.AreEqual(5.0, stats.Mean, TOLERANCE);
            Assert.AreEqual(Math.Sqrt(32.0 / 7.0), stats.StdDev, TOLERANCE);
            Assert.AreEqual(2.0, stats.Min, TOLERANCE);
            Assert.AreEqual(9.0, stats.Max, TOLERANCE);
        }

        [Test]
        public void Add_LargeCommonOffset_StdDevStaysAccurate()
        {
            var stats = new RunningStats();

            foreach (double v in KNOWN_SET) stats.Add(1e6 + v);

            Assert.AreEqual(Math.Sqrt(32.0 / 7.0), stats.StdDev, 1e-6);
        }

        [Test]
        public void Reset_AfterValues_ClearsEverything()
        {
            var stats = new RunningStats();
            foreach (double v in KNOWN_SET) stats.Add(v);

            stats.Reset();

            Assert.AreEqual(0, stats.Count);
            Assert.AreEqual(0.0, stats.Mean, TOLERANCE);
            Assert.AreEqual(0.0, stats.StdDev, TOLERANCE);
        }
    }
}
