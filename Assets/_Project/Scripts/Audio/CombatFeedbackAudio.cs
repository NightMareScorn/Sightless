using Sightless.Combat;
using UnityEngine;

namespace Sightless.Audio
{
    /// <summary>
    /// Plays the result sound of every judgement so the outcome is audible with eyes closed
    /// (GDD 3.5): Perfect clang (pitched up half a step per consecutive Perfect, reset after 1 s),
    /// Partial clack, Hit thud, a light centred swing for a press with no attack, and a shorter,
    /// quieter swing for an early press while an attack is coming.
    /// Listens to <see cref="CombatDirector.Judged"/>; knows nothing about input or enemies.
    /// Not implemented yet (needs the mixer, GDD 3.5): "all other sounds muffled for 0.3 s" on Hit,
    /// three Perfect variants, the separate Stagger "boong".
    /// </summary>
    public sealed class CombatFeedbackAudio : MonoBehaviour
    {
        [SerializeField] private CombatDirector combat;

        private int _streak = -1;
        private double _lastPerfectTime = double.NegativeInfinity;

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
        /// A Whiff with no attack at all keeps the normal swing.
        /// </summary>
        public static void WhiffSound(CombatAudioConfig cfg, JudgementRecord r, out AudioClip clip, out float volumeDb)
        {
            bool early = r.Attack != null;
            clip = early ? cfg.EarlyWhiffClip : cfg.WhiffClip;
            volumeDb = early ? cfg.EarlyWhiffVolumeDb : cfg.WhiffVolumeDb;
        }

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
                    int steps = Mathf.Min(_streak, cfg.StreakMaxSteps);
                    float pitch = Mathf.Pow(2f, steps * cfg.StreakSemitoneStep / 12f);
                    scheduler.PlayNow(cfg.PerfectClip, new CueMix(sidePan, cfg.PerfectVolumeDb, 22000f, pitch));
                    break;
                }
                case CombatResult.Partial:
                    scheduler.PlayNow(cfg.PartialClip, new CueMix(sidePan, cfg.PartialVolumeDb));
                    break;
                case CombatResult.Hit:
                    _streak = -1;
                    scheduler.PlayNow(cfg.HitTakenClip, new CueMix(sidePan, cfg.HitTakenVolumeDb));
                    break;
                case CombatResult.Whiff:
                {
                    WhiffSound(cfg, r, out AudioClip clip, out float volumeDb);
                    scheduler.PlayNow(clip, new CueMix(0f, volumeDb));
                    break;
                }
            }
        }
    }
}
