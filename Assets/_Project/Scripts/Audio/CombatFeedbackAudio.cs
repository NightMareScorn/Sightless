using System.Collections.Generic;
using Sightless.Combat;
using Sightless.Settings;
using UnityEngine;

namespace Sightless.Audio
{
    /// <summary>
    /// Plays the result sound of every judgement so the outcome is audible with eyes closed
    /// (GDD 3.5): Perfect in three layers (clang, then ring, then sparks; pitched up half a step per
    /// consecutive Perfect, reset after 1 s), Partial clack, Hit thud (only when the hit hurts: <see cref="CombatDirector.PlayerHit"/>,
    /// never while the player is invulnerable, DEV-08), a light centred swing for a
    /// press with no attack, and a shorter, quieter swing for an early press while an attack is
    /// coming. Sounds with variants never repeat the variant played last (<see cref="VariantPicker"/>).
    /// An attack with its own result sounds (<see cref="AttackDefinition.OwnResultClips"/>: the Spear's roll,
    /// the Darts cut down) plays those instead of the Parry clang / clack, without the streak pitch.
    /// When an enemy's Stagger starts it plays the Stagger sound panned to that enemy (GDD 3.5; there is no
    /// separate "boong").
    /// A player Strike that reaches an enemy plays a placeholder (DEV-07 S7, real sounds in AUD-04), panned to the
    /// enemy: "connect" when it deals damage (ordinary enemies: every Strike), "guarded" only when the enemy guards outside the
    /// windows (the boss rule, <see cref="StrikeOutcome.Guarded"/>, 0 damage).
    /// The swing (whiff) of the press is unchanged.
    /// Listens to <see cref="CombatDirector.Judged"/>, <see cref="CombatDirector.PlayerHit"/>,
    /// <see cref="CombatDirector.EnemyStaggered"/> and <see cref="CombatDirector.StrikeLanded"/>.
    /// A Hit that hurts also muffles every other sound for 0.3 s (GDD 3.5, <see cref="HitMuffleEnvelope"/>): the cutoff of
    /// the low-pass of Music, Ambience, TextSounds and Effects is driven here; Tells (and so the hit sound) is never filtered.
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
        private int _lastStagger = -1;
        private int _lastOwnResult = -1;
        private int _lastStrikeConnect = -1;
        private int _lastStrikeGuarded = -1;
        private int _lastHit = -1;
        private HitMuffleEnvelope _muffle;
        private bool _muffleOpen = true;

        private void OnEnable()
        {
            if (combat == null) return;
            combat.Judged += OnJudged;
            combat.PlayerHit += OnPlayerHit;
            combat.EnemyStaggered += OnEnemyStaggered;
            combat.StrikeLanded += OnStrikeLanded;
        }

        private void OnDisable()
        {
            _muffle?.Clear();
            ApplyMuffle(22000f);
            if (combat == null) return;
            combat.Judged -= OnJudged;
            combat.PlayerHit -= OnPlayerHit;
            combat.EnemyStaggered -= OnEnemyStaggered;
            combat.StrikeLanded -= OnStrikeLanded;
        }

        /// <summary>
        /// Sound of a Strike that reached an enemy: the guarded variants when it guarded (boss rule, 0 damage), else
        /// the connect variants (S7). <paramref name="guarded"/> tells which, for the picker's memory.
        /// </summary>
        public static IReadOnlyList<AudioClip> StrikeSound(CombatAudioConfig cfg, in StrikeOutcome outcome,
            out float volumeDb, out bool guarded)
        {
            guarded = outcome.Guarded;
            volumeDb = guarded ? cfg.StrikeGuardedVolumeDb : cfg.StrikeConnectVolumeDb;
            return guarded ? cfg.StrikeGuardedClips : cfg.StrikeConnectClips;
        }

        private void OnStrikeLanded(IStrikeTarget target, StrikeOutcome outcome)
        {
            CombatAudioConfig cfg = combat.AudioConfig;
            AudioCueScheduler scheduler = combat.Scheduler;
            if (cfg == null || scheduler == null || target == null) return;
            IReadOnlyList<AudioClip> clips = StrikeSound(cfg, outcome, out float volumeDb, out bool guarded);
            AudioClip clip = guarded
                ? VariantPicker.Pick(clips, ref _lastStrikeGuarded, Random.value)
                : VariantPicker.Pick(clips, ref _lastStrikeConnect, Random.value);
            Vector2 offset = combat.Player != null ? target.Position - (Vector2)combat.Player.position : Vector2.right;
            scheduler.PlayNow(clip, EnemyMix(cfg.Spatial, cfg.SwapStereo, offset, volumeDb));
        }

        /// <summary>
        /// Mix of a sound coming from an enemy at <paramref name="enemyOffset"/> (enemy − player, units): the
        /// GDD 3.3 rules of the tells, so the Stagger is heard where the enemy stands.
        /// </summary>
        /// <param name="minCutoffHz">Floor of the distance low-pass (GDD 3.3, S4); 0 = none.</param>
        public static CueMix EnemyMix(in SpatialAudioSettings spatial, bool swapStereo, Vector2 enemyOffset, float volumeDb,
            float minCutoffHz = 0f)
        {
            float dx = swapStereo ? -enemyOffset.x : enemyOffset.x;
            int sign = (enemyOffset.x < 0f ? -1 : 1) * (swapStereo ? -1 : 1);
            return CueSpatializer.ForEnemy(dx, enemyOffset.magnitude, sign, spatial, volumeDb, 1f, minCutoffHz);
        }

        private void OnEnemyStaggered(IStrikeTarget target)
        {
            CombatAudioConfig cfg = combat.AudioConfig;
            AudioCueScheduler scheduler = combat.Scheduler;
            if (cfg == null || scheduler == null || target == null) return;
            Vector2 offset = combat.Player != null ? target.Position - (Vector2)combat.Player.position : Vector2.right;
            scheduler.PlayNow(VariantPicker.Pick(cfg.StaggerClips, ref _lastStagger, Random.value),
                EnemyMix(cfg.Spatial, cfg.SwapStereo, offset, cfg.StaggerVolumeDb));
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

        /// <summary>Pan of a result sound: a fraction of the attack's side (0 when the record has no attack).</summary>
        public static float SidePan(CombatAudioConfig cfg, in JudgementRecord r)
        {
            if (r.Attack == null) return 0f;
            float sign = (int)r.Attack.Side * (cfg.SwapStereo ? -1f : 1f);
            return sign * cfg.ResultPanTowardAttack;
        }

        private void OnPlayerHit(JudgementRecord r, int damage)
        {
            CombatAudioConfig cfg = combat.AudioConfig;
            AudioCueScheduler scheduler = combat.Scheduler;
            if (cfg == null || scheduler == null) return;
            scheduler.PlayNow(VariantPicker.Pick(cfg.HitTakenClips, ref _lastHit, Random.value),
                new CueMix(SidePan(cfg, r), cfg.HitTakenVolumeDb), CueRoute.Tells); // never muffled by itself
            _muffle ??= new HitMuffleEnvelope(cfg.Muffle);
            _muffle.Settings = cfg.Muffle;
            _muffle.Trigger(combat.Clock.Now);
            Muffle();
        }

        private void Update()
        {
            if (_muffle != null && combat != null && combat.Clock != null) Muffle();
        }

        /// <summary>Sets the cutoff of the muffled groups for this frame; open again (once) when the envelope is over.</summary>
        private void Muffle()
        {
            double now = combat.Clock.Now;
            if (_muffle.IsActive(now))
            {
                _muffleOpen = false;
                ApplyMuffle(_muffle.CutoffAt(now));
            }
            else if (!_muffleOpen)
            {
                _muffleOpen = true;
                ApplyMuffle(_muffle.Settings.OpenHz);
            }
        }

        private static void ApplyMuffle(float cutoffHz)
        {
            SightlessMixerConfig config = AudioRoutes.Config;
            if (config == null || config.Mixer == null) return;
            foreach (string parameter in MixerParameters.MuffleCutoffs) config.Mixer.SetFloat(parameter, cutoffHz);
        }

        private void OnJudged(JudgementRecord r)
        {
            CombatAudioConfig cfg = combat.AudioConfig;
            AudioCueScheduler scheduler = combat.Scheduler;
            if (cfg == null || scheduler == null) return;

            float sidePan = SidePan(cfg, r);

            AttackDefinition attack = (r.Source as IAttackSource)?.AttackOf(r.Attack);
            IReadOnlyList<AudioClip> own = AttackDefinition.OwnResultClips(attack, r.Result);
            if (own != null)
            {
                if (r.Result == CombatResult.Perfect)
                {
                    _streak = combat.Clock.Now - _lastPerfectTime <= cfg.StreakResetSeconds ? _streak + 1 : 0;
                    _lastPerfectTime = combat.Clock.Now;
                }
                scheduler.PlayNow(VariantPicker.Pick(own, ref _lastOwnResult, Random.value),
                    new CueMix(sidePan, attack.ResultVolumeDb));
                return;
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
                    _streak = -1; // the hit-taken sound waits for PlayerHit: none while invulnerable (DEV-08)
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
