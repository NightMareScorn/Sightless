using System.Collections.Generic;
using Sightless.Combat;
using UnityEngine;

namespace Sightless.Audio
{
    /// <summary>
    /// Plays the result sound of every judgement so the outcome is audible with eyes closed
    /// (GDD 3.5): Perfect in three layers (clang, then ring, then sparks; pitched up half a step per
    /// consecutive Perfect, reset after 1 s), Partial clack, Hit thud, a light centred swing for a
    /// press with no attack, and a shorter, quieter swing for an early press while an attack is
    /// coming. Sounds with variants never repeat the variant played last (<see cref="VariantPicker"/>).
    /// Listens to <see cref="CombatDirector.Judged"/>; knows nothing about input or enemies.
    /// Not implemented yet (needs the mixer, GDD 3.5): "all other sounds muffled for 0.3 s" on Hit,
    /// the separate Stagger "boong".
    /// </summary>
    public sealed class CombatFeedbackAudio : MonoBehaviour
    {
        [SerializeField] private CombatDirector combat;

        private int _streak = -1;
        private double _lastPerfectTime = double.NegativeInfinity;
        private int _lastTransient = -1;
        private int _lastRing = -1;
        private int _lastPartial = -1;
        private int _lastWhiff = -1;

        private void OnEnable()
        {
            if (combat != null) combat.Judged += OnJudged;
        }

        private void OnDisable()
        {
            if (combat != null) combat.Judged -= OnJudged;
        }

        /// <summary>
        /// Picks the whiff sound. A Whiff that carries an attack is an early press while a Tell is
        /// running: it gets the short, quieter early-whiff sound so it does not mask Tell 2.
        /// A Whiff with no attack at all keeps the normal swing, in the variant <paramref name="swing"/>.
        /// </summary>
        /// <param name="swing">Index into <see cref="CombatAudioConfig.WhiffClips"/> for the normal swing.</param>
        public static void WhiffSound(CombatAudioConfig cfg, JudgementRecord r, int swing, out AudioClip clip, out float volumeDb)
        {
            bool early = r.Attack != null;
            IReadOnlyList<AudioClip> swings = cfg.WhiffClips;
            clip = early ? cfg.EarlyWhiffClip : (swing >= 0 && swing < swings.Count ? swings[swing] : null);
            volumeDb = early ? cfg.EarlyWhiffVolumeDb : cfg.WhiffVolumeDb;
        }

        /// <summary>Pitch factor of the <paramref name="steps"/>-th consecutive Perfect (0 = the first).</summary>
        public static float StreakPitch(int steps, float semitoneStep, int maxSteps) =>
            Mathf.Pow(2f, Mathf.Clamp(steps, 0, maxSteps) * semitoneStep / 12f);

        private void OnJudged(JudgementRecord r)
        {
            CombatAudioConfig cfg = combat.AudioConfig;
            AudioCueScheduler scheduler = combat.Scheduler;
            if (cfg == null || scheduler == null) return;

            float sidePan = 0f;
            if (r.Attack != null)
            {
                float sign = (int)r.Attack.Side * (cfg.SwapStereo ? -1f : 1f);
                sidePan = sign * cfg.ResultPanTowardAttack;
            }

            switch (r.Result)
            {
                case CombatResult.Perfect:
                {
                    double now = combat.Clock.Now;
                    _streak = now - _lastPerfectTime <= cfg.StreakResetSeconds ? _streak + 1 : 0;
                    _lastPerfectTime = now;
                    float pitch = StreakPitch(_streak, cfg.StreakSemitoneStep, cfg.StreakMaxSteps);
                    var mix = new CueMix(sidePan, cfg.PerfectVolumeDb, 22000f, pitch);
                    scheduler.PlayNow(VariantPicker.Pick(cfg.PerfectTransients, ref _lastTransient, Random.value), mix);
                    scheduler.PlayAfter(VariantPicker.Pick(cfg.PerfectRings, ref _lastRing, Random.value),
                        cfg.PerfectRingDelaySeconds, mix);
                    scheduler.PlayAfter(cfg.PerfectSparks, cfg.PerfectSparksDelaySeconds, mix);
                    break;
                }
                case CombatResult.Partial:
                    scheduler.PlayNow(VariantPicker.Pick(cfg.PartialClips, ref _lastPartial, Random.value),
                        new CueMix(sidePan, cfg.PartialVolumeDb));
                    break;
                case CombatResult.Hit:
                    _streak = -1;
                    scheduler.PlayNow(cfg.HitTakenClip, new CueMix(sidePan, cfg.HitTakenVolumeDb));
                    break;
                case CombatResult.Whiff:
                {
                    int swing = VariantPicker.Next(cfg.WhiffClips.Count, _lastWhiff, Random.value);
                    if (r.Attack == null) _lastWhiff = swing;
                    WhiffSound(cfg, r, swing, out AudioClip clip, out float volumeDb);
                    scheduler.PlayNow(clip, new CueMix(0f, volumeDb));
                    break;
                }
            }
        }
    }
}
