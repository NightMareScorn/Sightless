using NUnit.Framework;
using Sightless.Audio;

namespace Sightless.Tests.Combat
{
    /// <summary>DEV-05: GDD 3.3 direction/distance rules for enemy cues (left/right must be audible).</summary>
    public class CueSpatializerTests
    {
        private const float MIN_PAN = 0.6f;          // GDD 3.3: attacks never centred
        private const float FULL_PAN_DISTANCE = 8f;  // GDD 3.3
        private const float NEAR = 2f;               // GDD 3.3: 0 dB / 22 kHz at ≤ 2 u
        private const float FAR = 12f;               // GDD 3.3: -12 dB / 2 kHz at 12 u
        private const float FAR_DB = -12f;
        private const float TOL = 1e-4f;

        private static SpatialAudioSettings Gdd => SpatialAudioSettings.GddDefault;

        [Test]
        public void Pan_LeftIsNegative_RightIsPositive()
        {
            Assert.Less(CueSpatializer.Pan(-4f, -1, Gdd), 0f);
            Assert.Greater(CueSpatializer.Pan(4f, 1, Gdd), 0f);
        }

        [Test]
        public void Pan_FollowsGddFormula()
        {
            Assert.AreEqual(-0.8f, CueSpatializer.Pan(-4f, -1, Gdd), TOL);   // -(0.6 + 0.4 * 0.5)
            Assert.AreEqual(1.0f, CueSpatializer.Pan(FULL_PAN_DISTANCE, 1, Gdd), TOL);
            Assert.AreEqual(1.0f, CueSpatializer.Pan(20f, 1, Gdd), TOL);
        }

        [Test]
        public void Pan_IsNeverCentred()
        {
            Assert.AreEqual(MIN_PAN, CueSpatializer.Pan(0.0001f, 1, Gdd), 1e-3f);
            Assert.AreEqual(-MIN_PAN, CueSpatializer.Pan(0f, -1, Gdd), TOL); // dx = 0 uses the attack's side
            Assert.AreEqual(MIN_PAN, CueSpatializer.Pan(0f, 1, Gdd), TOL);
        }

        [Test]
        public void Gain_EndPoints()
        {
            Assert.AreEqual(0f, CueSpatializer.GainDb(NEAR, Gdd), TOL);
            Assert.AreEqual(0f, CueSpatializer.GainDb(1f, Gdd), TOL);
            Assert.AreEqual(FAR_DB, CueSpatializer.GainDb(FAR, Gdd), TOL);
            Assert.AreEqual(FAR_DB, CueSpatializer.GainDb(30f, Gdd), TOL);
            Assert.AreEqual(FAR_DB * 0.5f, CueSpatializer.GainDb((NEAR + FAR) * 0.5f, Gdd), TOL);
        }

        [TestCase(10000f)] // Darts (DEV-07 S4)
        [TestCase(5000f)]  // Spear: Tell 2 at 2-4 kHz
        public void Cutoff_WithFloor_NeverBelowTheFloor_VolumeStillDrops(float floor)
        {
            CueMix far = CueSpatializer.ForEnemy(-FAR, FAR, -1, Gdd, 0f, 1f, floor);
            Assert.AreEqual(floor, far.LowpassHz, 0.5f, "the GDD curve gives 2 kHz at 12 u; the floor wins");
            Assert.AreEqual(FAR_DB, far.VolumeDb, TOL, "distance attenuation unchanged");

            CueMix near = CueSpatializer.ForEnemy(-NEAR, NEAR, -1, Gdd, 0f, 1f, floor);
            Assert.AreEqual(22000f, near.LowpassHz, 0.5f, "above the floor the curve is unchanged");
        }

        [Test]
        public void Cutoff_SaberFloor2k_IsThePlainCurve()
        {
            for (float d = 0f; d <= FAR + 2f; d += 0.5f)
                Assert.AreEqual(CueSpatializer.CutoffHz(d, Gdd), CueSpatializer.CutoffHz(d, Gdd, 2000f), 0.5f, $"d = {d}");
        }

        [Test]
        public void Cutoff_EndPoints()
        {
            Assert.AreEqual(22000f, CueSpatializer.CutoffHz(NEAR, Gdd), 0.5f);
            Assert.AreEqual(2000f, CueSpatializer.CutoffHz(FAR, Gdd), 0.5f);
        }
    }
}
