using System.Collections.Generic;
using NUnit.Framework;
using Sightless.Combat;
using Sightless.Enemies;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.Enemies
{
    /// <summary>
    /// DEV-07: the enemy data assets match the spec (GDD 2.3, 3.2, 5.6): health, correct response, Tell 2
    /// offsets measured on the files, pitch variation and every sound slot filled.
    /// </summary>
    public class EnemyAssetTests
    {
        private const string ATTACKS = "Assets/_Project/Data/Attacks/";
        private const string ENEMIES = "Assets/_Project/Data/Enemies/";
        private const float EPS = 1e-5f;

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.IsNotNull(asset, path);
            return asset;
        }

        private static void AssertClips(IReadOnlyList<AudioClip> clips, params string[] names)
        {
            Assert.AreEqual(names.Length, clips.Count);
            for (int i = 0; i < names.Length; i++)
            {
                Assert.IsNotNull(clips[i], $"slot {i} is empty");
                Assert.AreEqual(names[i], clips[i].name);
            }
        }

        [TestCase("Enemy_SaberBandit.asset", 70)]
        [TestCase("Enemy_Spearman.asset", 80)]
        [TestCase("Enemy_DartThrower.asset", 40)]
        public void Profile_HasGddHealth_AndOrdinaryWindows(string file, int health)
        {
            // GDD v2.2 5.6 (provisional health); ordinary enemies never guard outside the windows (DEV-26 C).
            var profile = Load<EnemyCombatProfile>(ENEMIES + file);
            Assert.AreEqual(health, profile.MaxHealth);
            Assert.IsFalse(profile.Windows.GuardsOutsideWindows);
            Assert.IsTrue(profile.Windows.PerfectCutsCombo);
            Assert.AreEqual(1f, profile.Windows.MidComboStaggerSeconds, EPS);
            Assert.AreEqual(1f, profile.Windows.LastHitStaggerSeconds, EPS);
            Assert.AreEqual(0.6f, profile.Windows.OpeningSeconds, EPS);
        }

        [TestCase("Attack_Saber.asset", AttackReachShape.Front, 2f, 2000f, 0f)]
        [TestCase("Attack_Spear.asset", AttackReachShape.Front, 3f, 5000f, 0f)]
        [TestCase("Attack_Darts.asset", AttackReachShape.AroundAimPoint, 1.5f, 10000f, 10f)]
        public void Attack_HasGddReach_TellLowPassFloor_AndMaxRange(string file, AttackReachShape shape, float reach,
            float floorHz, float maxRange)
        {
            // DEV-07 S3b (GDD 2.3, 5.6), S4 (GDD 3.3), T2 (Darts thrown from at most 10 u).
            var attack = Load<AttackDefinition>(ATTACKS + file);
            Assert.AreEqual(shape, attack.ReachShape);
            Assert.AreEqual(reach, attack.ReachUnits, EPS);
            Assert.AreEqual(floorHz, attack.MinTellLowPassHz, EPS);
            Assert.AreEqual(maxRange, attack.MaxRangeUnits, EPS);
        }

        [Test]
        public void Spear_IsADodgeFacingEitherWay_WithItsOwnSounds()
        {
            var spear = Load<AttackDefinition>(ATTACKS + "Attack_Spear.asset");

            Assert.AreEqual(CombatResponse.Dodge, spear.CorrectResponse);
            Assert.IsFalse(spear.RequiresFacing);
            Assert.AreEqual(1f, spear.LeadTimeSeconds, EPS);
            Assert.AreEqual(0.150f, spear.Tell2OffsetSeconds, EPS);
            Assert.AreEqual(0.03f, spear.PitchVariation, EPS);
            AssertClips(spear.Tell1Clips, "sfx_spear_tell1_a", "sfx_spear_tell1_b");
            AssertClips(spear.Tell2Clips, "sfx_spear_tell2_a", "sfx_spear_tell2_b");
            AssertClips(spear.PerfectResultClips, "sfx_dodge_spear");
            AssertClips(spear.PartialResultClips, "sfx_dodge_spear");
        }

        [Test]
        public void Darts_IsAStrikeFacingTheThrower_WithNoPitchVariation()
        {
            var darts = Load<AttackDefinition>(ATTACKS + "Attack_Darts.asset");

            Assert.AreEqual(CombatResponse.Strike, darts.CorrectResponse);
            Assert.IsTrue(darts.RequiresFacing);
            Assert.AreEqual(1f, darts.LeadTimeSeconds, EPS);
            Assert.AreEqual(0.112f, darts.Tell2OffsetSeconds, EPS);
            Assert.AreEqual(0f, darts.PitchVariation, "pitch is information (GDD 3.2)");
            AssertClips(darts.Tell1Clips, "sfx_darts_tell1");
            AssertClips(darts.Tell2Clips, "sfx_darts_tell2");
            AssertClips(darts.PerfectResultClips, "sfx_darts_cut_b");
            AssertClips(darts.PartialResultClips, "sfx_darts_cut_a");
        }

        [Test]
        public void DartThrower_ReflectsAt30_For15_WithTheReturnSound()
        {
            ReflectedDartsSettings s = Load<EnemyCombatProfile>(ENEMIES + "Enemy_DartThrower.asset").ReflectedDarts;
            Assert.AreEqual(30f, s.Speed, EPS);
            Assert.AreEqual(15, s.Damage);
            Assert.AreEqual(0.1f, s.LaunchDelaySeconds, EPS);
            Assert.IsNotNull(s.ReturnClip);
            Assert.AreEqual("sfx_darts_return", s.ReturnClip.name);
        }

        [Test]
        public void Saber_StillUsesTheSharedParrySounds_AndRequiresFacing()
        {
            var saber = Load<AttackDefinition>(ATTACKS + "Attack_Saber.asset");
            Assert.IsTrue(saber.RequiresFacing);
            Assert.AreEqual(0, saber.PerfectResultClips.Count);
            Assert.AreEqual(0, saber.PartialResultClips.Count);
        }

        [Test]
        public void SaberRhythm_IsTwoSlashesHalfASecondApart()
        {
            var rhythm = Load<EnemyRhythm>(ATTACKS + "Rhythm_SaberBandit.asset");
            Assert.AreEqual(2, rhythm.SlashesPerCombo);
            Assert.AreEqual(0.5f, rhythm.GapAfter(0), EPS);
        }

        [Test]
        public void SpearRhythm_IsASingleThrust()
        {
            Assert.AreEqual(1, Load<EnemyRhythm>(ATTACKS + "Rhythm_Spearman.asset").SlashesPerCombo);
        }

        // ---------- GDD v2.2 5.6 checks with the real data ----------

        private static StrikeFrameData Strikes() =>
            Load<StrikeConfig>("Assets/_Project/Data/Config/StrikeConfig.asset").ToFrameData();

        [Test]
        public void SaberBandit_CounterPlusAFullCombo_Kills_ButNotWithoutTheLastHit()
        {
            var profile = Load<EnemyCombatProfile>(ENEMIES + "Enemy_SaberBandit.asset");
            StrikeFrameData s = Strikes();
            int counterAndTwo = s.Counter.Damage + s.Combo(0).Damage + s.Combo(1).Damage;
            Assert.Less(counterAndTwo, profile.MaxHealth);
            Assert.GreaterOrEqual(counterAndTwo + s.Combo(2).Damage, profile.MaxHealth);
        }

        [Test]
        public void DartThrower_ThreeReflectedVolleys_Kill_TwoDoNot()
        {
            var profile = Load<EnemyCombatProfile>(ENEMIES + "Enemy_DartThrower.asset");
            int darts = profile.ReflectedDarts.Damage;
            Assert.AreEqual(15, darts);
            Assert.Less(2 * darts, profile.MaxHealth);
            Assert.GreaterOrEqual(3 * darts, profile.MaxHealth);
        }

        [Test]
        public void Spearman_CounterPlusAFullCombo_DoesNotKill()
        {
            // User decision Q8c: the Spearman is meant to be harder (73 < 80).
            var profile = Load<EnemyCombatProfile>(ENEMIES + "Enemy_Spearman.asset");
            StrikeFrameData s = Strikes();
            Assert.Less(s.Counter.Damage + s.Combo(0).Damage + s.Combo(1).Damage + s.Combo(2).Damage, profile.MaxHealth);
        }
    }
}
