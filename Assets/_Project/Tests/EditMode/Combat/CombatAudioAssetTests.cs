using System.Collections.Generic;
using NUnit.Framework;
using Sightless.Audio;
using Sightless.Combat;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.Combat
{
    /// <summary>
    /// AUD-02: the combat data assets carry the Saber sound set of GDD 3.2 and 3.5 (two Tell 1,
    /// two Tell 2, Perfect in three layers, two Partial, two whiff), with no empty slot.
    /// </summary>
    public class CombatAudioAssetTests
    {
        private const string AUDIO_CONFIG_PATH = "Assets/_Project/Data/Attacks/CombatAudioConfig.asset";
        private const string SABER_PATH = "Assets/_Project/Data/Attacks/Attack_Saber.asset";
        private const int TELL_VARIANTS = 2;
        private const int TRANSIENT_VARIANTS = 3;
        private const int RING_VARIANTS = 2;
        private const int PARTIAL_VARIANTS = 2;
        private const int WHIFF_VARIANTS = 2;
        private const int STAGGER_VARIANTS = 2;

        private static void AssertFilled(IReadOnlyList<AudioClip> clips, int expected, string what)
        {
            Assert.AreEqual(expected, clips.Count, what);
            var seen = new HashSet<AudioClip>();
            for (int i = 0; i < clips.Count; i++)
            {
                Assert.IsNotNull(clips[i], $"{what}[{i}] is empty");
                Assert.IsTrue(seen.Add(clips[i]), $"{what}[{i}] repeats another variant");
            }
        }

        [Test]
        public void CombatAudioConfig_HasEveryResultSound()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<CombatAudioConfig>(AUDIO_CONFIG_PATH);
            Assert.IsNotNull(cfg, AUDIO_CONFIG_PATH);

            AssertFilled(cfg.PerfectTransients, TRANSIENT_VARIANTS, "perfectTransients");
            AssertFilled(cfg.PerfectRings, RING_VARIANTS, "perfectRings");
            Assert.IsNotNull(cfg.PerfectSparks, "perfectSparks");
            AssertFilled(cfg.PartialClips, PARTIAL_VARIANTS, "partialClips");
            AssertFilled(cfg.WhiffClips, WHIFF_VARIANTS, "whiffClips");
            Assert.IsNotNull(cfg.EarlyWhiffClip, "earlyWhiffClip");
            AssertFilled(cfg.HitTakenClips, 2, "hitTakenClips");
            AssertFilled(cfg.StaggerClips, STAGGER_VARIANTS, "staggerClips");
            Assert.AreEqual("sfx_hit_a", cfg.HitTakenClips[0].name, "AUD-04: the real hit sounds");
            Assert.AreEqual("sfx_hit_b", cfg.HitTakenClips[1].name);
        }

        [Test]
        public void StrikeSounds_AreTheRealClips_ConnectWhenItHurts_GuardedAtZero()
        {
            // DEV-07 S7 (tracker A105, A106); the real clips came with AUD-04.
            var cfg = AssetDatabase.LoadAssetAtPath<CombatAudioConfig>(AUDIO_CONFIG_PATH);
            AssertFilled(cfg.StrikeConnectClips, 2, "strikeConnectClips");
            AssertFilled(cfg.StrikeGuardedClips, 2, "strikeGuardedClips");
            Assert.AreEqual("sfx_strike_connect_a", cfg.StrikeConnectClips[0].name);
            Assert.AreEqual("sfx_strike_connect_b", cfg.StrikeConnectClips[1].name);
            Assert.AreEqual("sfx_strike_guarded_a", cfg.StrikeGuardedClips[0].name);
            Assert.AreEqual("sfx_strike_guarded_b", cfg.StrikeGuardedClips[1].name);

            var opening = new StrikeOutcome(10, false, VulnerabilityState.Opening);
            var counter = new StrikeOutcome(35, true, VulnerabilityState.Staggered);
            var guarded = StrikeOutcome.GuardedStrike(VulnerabilityState.Normal);
            var outside = new StrikeOutcome(10, false, VulnerabilityState.Normal); // GDD v2.2: ordinary enemies take it

            Assert.AreSame(cfg.StrikeConnectClips, CombatFeedbackAudio.StrikeSound(cfg, opening, out _, out bool g1));
            Assert.IsFalse(g1);
            Assert.AreSame(cfg.StrikeConnectClips, CombatFeedbackAudio.StrikeSound(cfg, counter, out _, out _));
            Assert.AreSame(cfg.StrikeConnectClips, CombatFeedbackAudio.StrikeSound(cfg, outside, out _, out bool g0));
            Assert.IsFalse(g0, "a Strike outside the windows on an ordinary enemy connects");
            Assert.AreSame(cfg.StrikeGuardedClips, CombatFeedbackAudio.StrikeSound(cfg, guarded, out float db, out bool g2));
            Assert.IsTrue(g2);
            Assert.AreEqual(cfg.StrikeGuardedVolumeDb, db);
        }

        [Test]
        public void SaberAttack_HasBothTellsInTwoVariants()
        {
            var saber = AssetDatabase.LoadAssetAtPath<AttackDefinition>(SABER_PATH);
            Assert.IsNotNull(saber, SABER_PATH);

            AssertFilled(saber.Tell1Clips, TELL_VARIANTS, "tell1Clips");
            AssertFilled(saber.Tell2Clips, TELL_VARIANTS, "tell2Clips");
        }

        [Test]
        public void PerfectRing_StartsAfterTheClang_AndSparksAfterTheRing()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<CombatAudioConfig>(AUDIO_CONFIG_PATH);

            Assert.Greater(cfg.PerfectRingDelaySeconds, 0f);
            Assert.Greater(cfg.PerfectSparksDelaySeconds, cfg.PerfectRingDelaySeconds);
        }

        [TestCase(0, 1f)]
        [TestCase(1, 1.0594631f)]
        [TestCase(4, 1.2599210f)]
        [TestCase(9, 1.2599210f)]
        public void StreakPitch_RisesHalfAStepPerPerfect_UpToTheCap(int steps, float expected)
        {
            Assert.AreEqual(expected, CombatFeedbackAudio.StreakPitch(steps, 1f, 4), 1e-5f);
        }

        [Test]
        public void StreakPitch_BeforeAnyPerfect_IsUnchanged()
        {
            Assert.AreEqual(1f, CombatFeedbackAudio.StreakPitch(-1, 1f, 4), 1e-6f);
        }
    }
}
