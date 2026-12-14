using System.Collections.Generic;
using NUnit.Framework;
using Sightless.Combat;
using Sightless.Enemies;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.Combat
{
    /// <summary>
    /// DEV-28 (spec C): the Tell 1 of a combo tells how many hits come, and every Tell 1 sound ends before Tell 2 of the
    /// first hit (lead − Tell 2 offset), with the lead times unchanged.
    /// </summary>
    public class Tell1ByHitsTests
    {
        private const string ATTACKS = "Assets/_Project/Data/Attacks/";

        [TestCase("Attack_Saber.asset", "Rhythm_SaberBandit.asset", 1, "sfx_saber_tell1_a")]
        [TestCase("Attack_Saber.asset", "Rhythm_SaberBandit.asset", 2, "sfx_saber_tell1_n2_ph")]
        [TestCase("Attack_Saber.asset", "Rhythm_SaberBandit.asset", 3, "sfx_saber_tell1_n3_ph")]
        [TestCase("Attack_Spear.asset", "Rhythm_Spearman.asset", 1, "sfx_spear_tell1_n1_ph")]
        [TestCase("Attack_Spear.asset", "Rhythm_Spearman.asset", 2, "sfx_spear_tell1_n2_ph")]
        [TestCase("Attack_Darts.asset", "Rhythm_DartThrower.asset", 1, "sfx_darts_tell1")]
        [TestCase("Attack_Darts.asset", "Rhythm_DartThrower.asset", 2, "sfx_darts_tell1_n2_ph")]
        [TestCase("Attack_Darts.asset", "Rhythm_DartThrower.asset", 3, "sfx_darts_tell1_n3_ph")]
        public void EveryHitCountOfItsRhythm_HasItsOwnTell1(string attackFile, string rhythmFile, int hits, string firstClip)
        {
            var attack = Load<AttackDefinition>(attackFile);
            var rhythm = Load<EnemyRhythm>(rhythmFile);
            Assert.That(hits, Is.InRange(rhythm.MinHits, rhythm.MaxHits));

            IReadOnlyList<AudioClip> clips = attack.Tell1ClipsFor(hits);

            Assert.IsNotEmpty(clips);
            Assert.AreEqual(firstClip, clips[0].name);
        }

        [TestCase("Attack_Saber.asset")]
        [TestCase("Attack_Spear.asset")]
        [TestCase("Attack_Darts.asset")]
        public void EveryTell1_EndsBeforeTell2OfTheFirstHit(string attackFile)
        {
            var attack = Load<AttackDefinition>(attackFile);
            float budget = attack.LeadTimeSeconds - attack.Tell2OffsetSeconds;
            var all = new List<AudioClip>(attack.Tell1Clips);
            foreach (AttackDefinition.Tell1ForHits t in attack.Tell1ByHits) all.AddRange(t.clips);

            foreach (AudioClip clip in all)
            {
                Assert.IsNotNull(clip);
                // The widest pitch variation shortens a clip at most; a slower one stretches it by 1/(1 − v).
                float longest = clip.length / (1f - attack.PitchVariation);
                Assert.LessOrEqual(longest, budget, $"{clip.name}: {longest:0.000} s > {budget:0.000} s");
            }
        }

        [Test]
        public void ACountWithNoEntry_FallsBackToTell1Clips()
        {
            var saber = Load<AttackDefinition>("Attack_Saber.asset");

            Assert.AreSame(saber.Tell1Clips, saber.Tell1ClipsFor(7));
        }

        private static T Load<T>(string file) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(ATTACKS + file);
            Assert.IsNotNull(asset, file);
            return asset;
        }
    }
}
