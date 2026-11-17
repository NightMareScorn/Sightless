using System;
using Sightless.Audio;
using Sightless.Combat;
using UnityEngine;

namespace Sightless.Enemies
{
    /// <summary>
    /// DEV-05 Saber Bandit (GDD 5.6): stands still and attacks on the rhythm in <see cref="EnemyRhythm"/>.
    /// For every slash it schedules Tell 1 at T - lead and Tell 2 at T - 0.25 s with PlayScheduled
    /// (GDD 3.1, tech doc §2.1), panned / attenuated by its offset from the player (GDD 3.3), and registers
    /// the attack with the <see cref="CombatResolver"/>. Works on either side of the player: the side is
    /// measured when the slash is planned.
    ///
    /// Perfect → staggers (GDD 2.4: 0.6 s) and drops the rest of the current combo. Hit → raises
    /// <see cref="PlayerHit"/> and logs; health is DEV-08. Visual is a placeholder tinted by phase.
    /// </summary>
    public sealed class SaberBandit : MonoBehaviour
    {
        [SerializeField] private AttackDefinition attack;
        [SerializeField] private EnemyRhythm rhythm;
        [SerializeField] private CombatDirector combat;

        [Tooltip("Added to the rhythm's first delay, so two bandits can alternate.")]
        [SerializeField, Min(0f)] private float phaseOffsetSeconds;

        [Header("Placeholder visual")]
        [SerializeField] private SpriteRenderer body;
        [SerializeField] private Color idleColor = new Color32(0x6b, 0x64, 0x70, 0xff);
        [SerializeField] private Color windupColor = new Color32(0xc8, 0x8a, 0x3c, 0xff);
        [SerializeField] private Color swingColor = new Color32(0xd0, 0x3c, 0x3c, 0xff);
        [SerializeField] private Color staggerColor = new Color32(0xf0, 0xf0, 0xf0, 0xff);

        private struct SlashCues
        {
            public ScheduledCue Tell1;
            public ScheduledCue Tell2;
        }

        private readonly LiveAttackTracker<SlashCues> _live = new LiveAttackTracker<SlashCues>();
        private double _nextActive = double.NaN;
        private int _slashIndex;
        private double _staggerEnd = double.NegativeInfinity;
        private System.Random _rng;
        private int _lastTell1 = -1;
        private int _lastTell2 = -1;

        /// <summary>A slash from this bandit connected. Health subscribes later (DEV-08).</summary>
        public event Action<JudgementRecord> PlayerHit;
        /// <summary>A slash from this bandit was blocked (Perfect or Partial).</summary>
        public event Action<JudgementRecord> Blocked;

        /// <summary>True during the post-Perfect stagger.</summary>
        public bool IsStaggered => combat != null && combat.Clock != null && combat.Clock.Now < _staggerEnd;

        /// <summary>The attack this bandit uses.</summary>
        public AttackDefinition Attack => attack;

        private void Awake()
        {
            // Deterministic per instance; pitch variants only (GDD 3.2: ±3%).
            _rng = new System.Random(name.GetHashCode());
        }

        private void OnEnable()
        {
            if (combat != null) combat.Judged += OnJudged;
        }

        private void OnDisable()
        {
            if (combat != null) combat.Judged -= OnJudged;
            CancelLive();
        }

        private void Start()
        {
            if (attack == null || rhythm == null || combat == null)
            {
                Debug.LogError($"[SaberBandit] {name}: attack, rhythm and combat must be assigned.", this);
                enabled = false;
                return;
            }
            _nextActive = combat.Clock.Now + rhythm.FirstActiveDelaySeconds + phaseOffsetSeconds;
            _slashIndex = 0;
        }

        private void Update()
        {
            if (double.IsNaN(_nextActive)) return;
            double now = combat.Clock.Now;
            if (now < _staggerEnd) return;

            // Never schedule a tell in the past (hitch, pause): skip slashes whose Tell 1 is already due.
            while (_nextActive - attack.LeadTimeSeconds < now) Advance();

            while (_nextActive - attack.LeadTimeSeconds - rhythm.ScheduleAheadSeconds <= now)
            {
                PlanSlash(_nextActive);
                Advance();
            }
        }

        private void LateUpdate()
        {
            if (body == null || combat == null || combat.Clock == null) return;
            double now = combat.Clock.Now;
            Color c = idleColor;
            if (now < _staggerEnd) c = staggerColor;
            else
            {
                for (int i = 0; i < _live.Count; i++)
                {
                    double t = _live.AttackAt(i).ActiveTime;
                    if (now >= t - attack.Tell2OffsetSeconds) { c = swingColor; break; }
                    if (now >= t - attack.LeadTimeSeconds) c = windupColor;
                }
            }
            body.color = c;
        }

        private void Advance()
        {
            if (_slashIndex < rhythm.SlashesPerCombo - 1)
            {
                _nextActive += rhythm.GapAfter(_slashIndex);
                _slashIndex++;
            }
            else
            {
                _nextActive += rhythm.ComboIntervalSeconds;
                _slashIndex = 0;
            }
        }

        private void PlanSlash(double activeTime)
        {
            Transform player = combat.Player;
            Vector2 offset = player != null ? (Vector2)(transform.position - player.position) : Vector2.right;
            CombatSide side = CombatSides.FromOffset(offset.x);

            CombatAudioConfig cfg = combat.AudioConfig;
            SpatialAudioSettings spatial = cfg != null ? cfg.Spatial : SpatialAudioSettings.GddDefault;
            float dx = cfg != null && cfg.SwapStereo ? -offset.x : offset.x;
            int sideSign = (int)side * (cfg != null && cfg.SwapStereo ? -1 : 1);

            CueMix tell1 = CueSpatializer.ForEnemy(dx, offset.magnitude, sideSign, spatial, attack.TellVolumeDb, RandomPitch());
            CueMix tell2 = CueSpatializer.ForEnemy(dx, offset.magnitude, sideSign, spatial, attack.TellVolumeDb, RandomPitch());

            AudioCueScheduler scheduler = combat.Scheduler;
            var cues = new SlashCues
            {
                Tell1 = scheduler != null
                    ? scheduler.Schedule(VariantPicker.Pick(attack.Tell1Clips, ref _lastTell1, (float)_rng.NextDouble()),
                        activeTime - attack.LeadTimeSeconds, tell1)
                    : default,
                Tell2 = scheduler != null
                    ? scheduler.Schedule(VariantPicker.Pick(attack.Tell2Clips, ref _lastTell2, (float)_rng.NextDouble()),
                        activeTime - attack.Tell2OffsetSeconds, tell2)
                    : default,
            };
            _live.Add(combat.Resolver.RegisterAttack(attack.ToSpec(), side, activeTime, attack.LeadTimeSeconds, this), cues);
        }

        private float RandomPitch()
        {
            float v = attack.PitchVariation;
            return v <= 0f ? 1f : 1f + (float)(_rng.NextDouble() * 2.0 - 1.0) * v;
        }

        private void OnJudged(JudgementRecord r)
        {
            if (!ReferenceEquals(r.Source, this)) return;
            // A Whiff (early press) carries the attack it was early for, but that slash is still
            // coming: it must stay live (body colour, stagger cancel). Only real results end it.
            _live.OnJudged(r);

            switch (r.Result)
            {
                case CombatResult.Perfect:
                    Blocked?.Invoke(r);
                    Stagger();
                    break;
                case CombatResult.Partial:
                    Blocked?.Invoke(r);
                    break;
                case CombatResult.Hit:
                    Debug.Log($"[SaberBandit] {name} hit the player for {r.Attack.Spec.Damage} ({r.Reason}).", this);
                    PlayerHit?.Invoke(r);
                    break;
            }
        }

        private void Stagger()
        {
            double now = combat.Clock.Now;
            _staggerEnd = now + attack.StaggerSeconds;
            bool interrupted = CancelLive();
            if (interrupted)
            {
                // The rest of the combo is dropped; the next combo starts after the usual interval.
                _slashIndex = 0;
                _nextActive = _staggerEnd + rhythm.ComboIntervalSeconds;
            }
            else
            {
                // Keep the fixed rhythm unless the next Tell 1 would fall inside the stagger.
                _nextActive = Math.Max(_nextActive, _staggerEnd + attack.LeadTimeSeconds + rhythm.ScheduleAheadSeconds);
            }
        }

        /// <summary>Cancels every unresolved slash and its not-yet-started cues. Returns true if any.</summary>
        private bool CancelLive()
        {
            AudioCueScheduler scheduler = combat != null ? combat.Scheduler : null;
            CombatResolver resolver = combat != null ? combat.Resolver : null;
            return _live.CancelAll((a, cues) =>
            {
                if (scheduler != null)
                {
                    scheduler.Cancel(cues.Tell1);
                    scheduler.Cancel(cues.Tell2);
                }
                resolver?.CancelAttack(a);
            });
        }
    }
}
