using NUnit.Framework;
using Sightless.Combat;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.Combat
{
    /// <summary>
    /// DEV-07: the Strike reaches a 1.5 × 2 u box in front of the player (plan Q8), using the facing
    /// direction only (GDD 2.5: no mouse aim); and the StrikeConfig asset carries the GDD 2.5 frame data.
    /// </summary>
    public class StrikeReachTests
    {
        private const float REACH = 1.5f;
        private const float HEIGHT = 2f;
        private const float HALF_WIDTH = 0.4f;
        private const float BODY = 1.8f;
        private const string STRIKE_CONFIG_PATH = "Assets/_Project/Data/Config/StrikeConfig.asset";

        private static bool Hits(int facing, float targetX, float targetY = 0f) =>
            StrikeReach.Hits(Vector2.zero, facing, REACH, HEIGHT, new Vector2(targetX, targetY), HALF_WIDTH, BODY);

        [Test]
        public void TargetInFront_WithinReach_IsHit()
        {
            Assert.IsTrue(Hits(1, 1.2f));
            Assert.IsTrue(Hits(-1, -1.2f));
        }

        [Test]
        public void TargetBehind_IsNotHit()
        {
            Assert.IsFalse(Hits(1, -1.2f));
            Assert.IsFalse(Hits(-1, 1.2f));
        }

        [Test]
        public void BodyEdgeJustInsideTheReach_IsHit()
        {
            Assert.IsTrue(Hits(1, REACH + HALF_WIDTH - 0.01f));
            Assert.IsFalse(Hits(1, REACH + HALF_WIDTH + 0.01f));
        }

        [Test]
        public void TargetOnTopOfThePlayer_IsHitEitherWay()
        {
            Assert.IsTrue(Hits(1, 0f));
            Assert.IsTrue(Hits(-1, 0f));
        }

        [Test]
        public void TargetFarAboveOrBelow_IsNotHit()
        {
            Assert.IsFalse(Hits(1, 1f, HEIGHT + 0.1f));
            Assert.IsFalse(Hits(1, 1f, -BODY - 0.1f));
        }

        [Test]
        public void StrikeConfigAsset_MatchesGdd25()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<StrikeConfig>(STRIKE_CONFIG_PATH);
            Assert.IsNotNull(cfg, STRIKE_CONFIG_PATH);
            StrikeFrameData data = cfg.ToFrameData();
            StrikeFrameData gdd = StrikeFrameData.GddDefault;

            for (int i = 0; i < StrikeFrameData.COMBO_LENGTH; i++)
                Assert.AreEqual(gdd.Combo(i).ToString(), data.Combo(i).ToString(), $"combo hit {i + 1}");
            Assert.AreEqual(gdd.Air.ToString(), data.Air.ToString(), "air");
            Assert.AreEqual(gdd.Counter.ToString(), data.Counter.ToString(), "counter");
            Assert.AreEqual(gdd.ComboWindowSeconds, data.ComboWindowSeconds, 1e-6);
            Assert.AreEqual(gdd.FrameRate, data.FrameRate, 1e-6);
            Assert.AreEqual(REACH, cfg.Reach, 1e-6f);
            Assert.AreEqual(HEIGHT, cfg.ReachHeight, 1e-6f);
        }
    }
}
