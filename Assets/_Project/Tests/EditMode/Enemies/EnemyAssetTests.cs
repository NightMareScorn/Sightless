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

        [TestCase("Enemy_SaberBandit.asset", 40)]
        [TestCase("Enemy_Spearman.asset", 50)]
        public void Profile_HasGddHealth_AndOrdinaryWindows(string file, int health)
        {
            var profile = Load<EnemyCombatProfile>(ENEMIES + file);
            Assert.AreEqual(health, profile.MaxHealth);
            Assert.IsTrue(profile.Windows.PerfectCutsCombo);
            Assert.AreEqual(1f, profile.Windows.MidComboStaggerSeconds, EPS);
            Assert.AreEqual(1f, profile.Windows.LastHitStaggerSeconds, EPS);
            Assert.AreEqual(0.6f, profile.Windows.OpeningSeconds, EPS);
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
    }
}
