using System;
using System.Collections.Generic;
using Sightless.Audio;
using Sightless.Combat;
using UnityEngine;

namespace Sightless.Enemies
{
    /// <summary>
    /// A standing enemy that attacks on a fixed rhythm (GDD 5.6), shared by the Saber Bandit, the Spearman and
    /// the Dart Thrower. For every combo it schedules one Tell 1 at T − lead and a Tell 2 per hit at T − offset
    /// with PlayScheduled (GDD 3.1, tech doc §2.1), panned and attenuated by its offset from the player
    /// (GDD 3.3), and registers each hit with the <see cref="CombatResolver"/>.
    /// <para>
    /// Answers (GDD 2.5, GD-09): Perfect → Stagger (1.0 s) and the rest of the combo is dropped, the first Strike
    /// into it is a Counter; Partial or a successful dodge of the last hit → Opening (0.6 s); Hit → nothing
    /// opens and <see cref="PlayerHit"/> is raised for player health (DEV-08). Strikes outside a window are
    /// guarded. At 0 health the enemy cancels its pending attacks and leaves the fight; enabling it again
    /// respawns it at full health.
    /// </para>
    /// <para>
    /// Several enemies take turns (GDD 5.6, <see cref="AttackTokenScheduler"/> on the director): a combo is planned
    /// only once this enemy has the turn.
    /// </para>
    /// <para>
    /// An attack with a maximum range (Darts 10 u, T2) is not started while the player is farther away: the enemy
    /// skips its turn.
    /// </para>
    /// <para>
    /// Reach (GDD 2.3, 5.6; DEV-07 S3b): each attack is registered with a reach test the resolver asks once: at the
    /// press that answers it (T7), or at T when unanswered.
    /// A Front attack lands on the side the enemy faced when it was planned; a thrown attack is aimed at where the
    /// player stood at its Tell 1 (T2). Out of reach = Miss for both sides (no Hit, no window, no result sound).
    /// </para>
    /// Subclasses change what a Perfect or a Partial does (<see cref="OnPerfect"/>, <see cref="OnPartial"/>).
    /// The visual is a placeholder tinted by phase; it shows white ("revealed") only while staggered (GDD 4.1).
    /// </summary>
    public abstract class RhythmEnemy : MonoBehaviour, IStrikeTarget, IAttackSource
    {
        [SerializeField] private AttackDefinition attack;
        [SerializeField] private EnemyRhythm rhythm;
        [SerializeField] private EnemyCombatProfile profile;
        [SerializeField] private CombatDirector combat;

        [Tooltip("Added to the rhythm's first delay, so two enemies can alternate.")]
        [SerializeField, Min(0f)] private float phaseOffsetSeconds;

        [Header("Body (for the Strike reach)")]
        [SerializeField, Min(0.05f)] private float bodyHalfWidth = 0.4f;
        [SerializeField, Min(0.1f)] private float bodyHeight = 1.8f;

        [Header("Placeholder visual")]
        [SerializeField] private SpriteRenderer body;
        [SerializeField] private Color idleColor = new Color32(0x6b, 0x64, 0x70, 0xff);
        [SerializeField] private Color windupColor = new Color32(0xc8, 0x8a, 0x3c, 0xff);
        [SerializeField] private Color swingColor = new Color32(0xd0, 0x3c, 0x3c, 0xff);
        [Tooltip("Shown only while staggered: the enemy is revealed (GDD 4.1). Being struck never shows it.")]
        [SerializeField] private Color staggerColor = new Color32(0xf0, 0xf0, 0xf0, 0xff);

        private struct AttackCues
        {
            public ScheduledCue Tell1;
            public ScheduledCue Tell2;
            public bool IsLastHit;
        }

        private readonly LiveAttackTracker<AttackCues> _live = new LiveAttackTracker<AttackCues>();
        private readonly List<PlannedAttack> _planned = new List<PlannedAttack>();
        private readonly Dictionary<IncomingAttack, float> _aimX = new Dictionary<IncomingAttack, float>();
        private readonly Dictionary<IncomingAttack, int> _attackFacing = new Dictionary<IncomingAttack, int>();
        private BoxCollider2D _playerBox;
        private ComboPlanner _planner;
        private EnemyHealth _health;
        private EnemyVulnerability _vulnerability;
        private System.Random _rng;
        private bool _loggedOutOfRange;
        private int _lastTell1 = -1;
        private int _lastTell2 = -1;
        private bool _started;

        /// <summary>An attack from this enemy connected. Player health subscribes later (DEV-08).</summary>
        public event Action<JudgementRecord> PlayerHit;
        /// <summary>An attack from this enemy was answered (Perfect or Partial).</summary>
        public event Action<JudgementRecord> Blocked;
        /// <summary>This enemy reached 0 health.</summary>
        public event Action<RhythmEnemy> Died;

        /// <summary>The attack this enemy uses.</summary>
        public AttackDefinition Attack => attack;
        /// <summary>Health and damage windows.</summary>
        public EnemyCombatProfile Profile => profile;
        /// <summary>Health (valid after Start).</summary>
        public EnemyHealth Health => _health;
        /// <summary>Damage windows (valid after Start).</summary>
        public EnemyVulnerability Vulnerability => _vulnerability;
        /// <summary>The combat director.</summary>
        protected CombatDirector Combat => combat;
        /// <summary>Game-clock now (dsp seconds).</summary>
        protected double Now => combat != null && combat.Clock != null ? combat.Clock.Now : 0.0;
        /// <summary>Number of attacks registered and not yet judged.</summary>
        public int LiveAttackCount => _live.Count;

        /// <summary>True during a Stagger.</summary>
        public bool IsStaggered => _vulnerability != null && _vulnerability.StateAt(Now) == VulnerabilityState.Staggered;

        /// <inheritdoc />
        public string DisplayName => name;
        /// <inheritdoc />
        public Vector2 Position => transform.position;
        /// <inheritdoc />
        public float BodyHalfWidth => bodyHalfWidth;
        /// <inheritdoc />
        public float BodyHeight => bodyHeight;
        /// <inheritdoc />
        public bool IsAlive => isActiveAndEnabled && _health != null && !_health.IsDead;

        /// <inheritdoc />
        public bool CanBeCountered(double t) => IsAlive && _vulnerability.CanBeCounteredAt(t);

        /// <inheritdoc />
        public StrikeOutcome ReceiveStrike(StrikeKind kind, int damage, int ordinaryDamage, double activeTime)
        {
            if (!IsAlive) return new StrikeOutcome(0, false, VulnerabilityState.Normal);
            StrikeOutcome outcome = _vulnerability.ResolveStrike(kind, damage, ordinaryDamage, activeTime);
            int applied = _health.TakeDamage(outcome.Damage);
            outcome = outcome.WithApplied(applied, _health.IsDead);
            combat.ReportStruck(this, outcome);
            if (_health.IsDead) Die();
            return outcome;
        }

        /// <summary>Damage that ignores the windows (the Dart Thrower's own darts). Kills at 0.</summary>
        protected void TakeDirectDamage(int amount)
        {
            if (!IsAlive) return;
            int applied = _health.TakeDamage(amount);
            combat.ReportStruck(this, new StrikeOutcome(applied, false, _vulnerability.StateAt(Now), _health.IsDead),
                byStrike: false);
            if (_health.IsDead) Die();
        }

        protected virtual void Awake()
        {
            // Deterministic per instance; pitch variants only (GDD 3.2: ±3%).
            _rng = new System.Random(name.GetHashCode());
        }

        /// <summary>Default player half width when the player has no BoxCollider2D (u).</summary>
        private const float DEFAULT_PLAYER_HALF_WIDTH = 0.3f;

        /// <summary>The player's body centre x (u), or this enemy's x when there is no player.</summary>
        protected float PlayerCenterX
        {
            get
            {
                Transform p = combat != null ? combat.Player : null;
                if (p == null) return transform.position.x;
                if (_playerBox == null) _playerBox = p.GetComponent<BoxCollider2D>();
                return p.position.x + (_playerBox != null ? _playerBox.offset.x : 0f);
            }
        }

        /// <summary>Half the player's body width (u).</summary>
        protected float PlayerHalfWidth
        {
            get
            {
                Transform p = combat != null ? combat.Player : null;
                if (p != null && _playerBox == null) _playerBox = p.GetComponent<BoxCollider2D>();
                return _playerBox != null ? _playerBox.size.x * 0.5f : DEFAULT_PLAYER_HALF_WIDTH;
            }
        }

        /// <summary>
        /// Reach test of one attack for a player body centre at <paramref name="playerX"/> (GDD 2.3, 5.6). A Front attack
        /// lands on the side the enemy faced when it was planned; a thrown one around its aim point (taken at Tell 1, or
        /// the given position if not taken yet). The resolver asks it at the press (T7) or at T when unanswered.
        /// </summary>
        public virtual bool IsInReachAt(IncomingAttack a, float playerX)
        {
            if (combat == null || combat.Player == null) return true;
            int facing = a != null && _attackFacing.TryGetValue(a, out int f) ? f : (playerX < transform.position.x ? -1 : 1);
            float aimX = a != null && _aimX.TryGetValue(a, out float x) ? x : playerX;
            return AttackReach.IsInReach(attack.ReachShape, attack.ReachUnits, transform.position.x, facing,
                bodyHalfWidth, aimX, playerX, PlayerHalfWidth);
        }

        protected virtual void OnEnable()
        {
            if (combat == null) return;
            combat.Judged += OnJudged;
            combat.Answered += OnAnsweredRelay;
            combat.Register(this);
            if (_started) Respawn();
        }

        protected virtual void OnDisable()
        {
            if (combat == null) return;
            combat.Judged -= OnJudged;
            combat.Answered -= OnAnsweredRelay;
            combat.Unregister(this);
            combat.AttackTurns?.Disengage(this, Now); // left the fight: no longer one of the N (T3)
            CancelLive();
        }

        protected virtual void Start()
        {
            if (attack == null || rhythm == null || profile == null || combat == null)
            {
                Debug.LogError($"[{GetType().Name}] {name}: attack, rhythm, profile and combat must be assigned.", this);
                enabled = false;
                return;
            }
            _health = new EnemyHealth(profile.MaxHealth);
            _vulnerability = new EnemyVulnerability(profile.Windows);
            StartRhythm();
            _started = true;
        }

        /// <summary>Full health, no window, rhythm restarted from now (enabled again after death or despawn).</summary>
        protected virtual void Respawn()
        {
            _health.Reset(profile.MaxHealth);
            _vulnerability.Reset();
            StartRhythm();
        }

        private void StartRhythm()
        {
            _planner = new ComboPlanner(rhythm.GapsSeconds(), rhythm.ComboIntervalSeconds, attack.LeadTimeSeconds,
                rhythm.ScheduleAheadSeconds);
            _planner.Start(Now + rhythm.FirstActiveDelaySeconds + phaseOffsetSeconds);
        }

        protected virtual void Update()
        {
            if (_planner == null) return;
            _vulnerability.Settings = profile.Windows; // live tuning
            double now = Now;
            CaptureAimPoints(now);
            if (_vulnerability.StateAt(now) == VulnerabilityState.Staggered) return;

            _planned.Clear();
            AttackTokenScheduler turns = combat.AttackTurns;
            if (turns == null)
            {
                if (!PlayerWithinRange)
                {
                    if (_planner.IsDue(now)) LogOutOfRange();
                    return;
                }
                _loggedOutOfRange = false;
                if (_planner.TryPlanCombo(now, _planned))
                    foreach (PlannedAttack p in _planned) PlanAttack(p);
                return;
            }

            // Attack turns (GDD 5.6): wait for the turn, then plan the combo at the Tell 1 it grants.
            if (!_planner.IsDue(now)) return;
            if (!PlayerWithinRange)
            {
                // Too far to throw (T2): skip the turn and let another enemy have it.
                turns.Release(this, now);
                LogOutOfRange();
                return;
            }
            _loggedOutOfRange = false;
            double ahead = rhythm.ScheduleAheadSeconds;
            turns.Request(this);
            if (!turns.TryTake(this, now, _planner.DesiredTell1, ahead, out double tell1)) return;
            turns.Hold(this, _planner.PlanComboAt(tell1, _planned));
            foreach (PlannedAttack p in _planned) PlanAttack(p);
        }

        protected virtual void LateUpdate()
        {
            if (body == null || combat == null || combat.Clock == null || _vulnerability == null) return;
            body.color = BodyColor(Now);
        }

        /// <summary>Placeholder colour: revealed while staggered, otherwise tinted by the attack phase (debug only).</summary>
        protected virtual Color BodyColor(double now)
        {
            if (_vulnerability.IsRevealedAt(now)) return staggerColor;
            Color c = idleColor;
            for (int i = 0; i < _live.Count; i++)
            {
                IncomingAttack a = _live.AttackAt(i);
                if (now >= a.ActiveTime - attack.Tell2OffsetSeconds) return swingColor;
                if (now >= a.ActiveTime - a.LeadTime) c = windupColor;
            }
            return c;
        }

        /// <summary>True when the player is within this attack's maximum range (no limit when it has none).</summary>
        private bool PlayerWithinRange =>
            combat == null || combat.Player == null
            || AttackReach.WithinRange(transform.position.x, PlayerCenterX, attack.MaxRangeUnits);

        private void LogOutOfRange()
        {
            if (_loggedOutOfRange) return;
            _loggedOutOfRange = true;
            Debug.Log($"[{GetType().Name}] {name}: player farther than {attack.MaxRangeUnits:0.#} u, skips its turn.", this);
        }

        /// <summary>A thrown attack is aimed at where the player stands at its Tell 1 (T2).</summary>
        private void CaptureAimPoints(double now)
        {
            if (attack.ReachShape != AttackReachShape.AroundAimPoint) return;
            for (int i = 0; i < _live.Count; i++)
            {
                IncomingAttack a = _live.AttackAt(i);
                if (!_aimX.ContainsKey(a) && now >= AttackReach.AimTime(a.ActiveTime, a.LeadTime))
                    _aimX[a] = PlayerCenterX;
            }
        }

        /// <summary>The placeholder body renderer (may be null).</summary>
        protected SpriteRenderer Body => body;

        private void PlanAttack(in PlannedAttack p)
        {
            Transform player = combat.Player;
            Vector2 offset = player != null ? (Vector2)(transform.position - player.position) : Vector2.right;
            CombatSide side = CombatSides.FromOffset(offset.x);

            CombatAudioConfig cfg = combat.AudioConfig;
            SpatialAudioSettings spatial = cfg != null ? cfg.Spatial : SpatialAudioSettings.GddDefault;
            float dx = cfg != null && cfg.SwapStereo ? -offset.x : offset.x;
            int sideSign = (int)side * (cfg != null && cfg.SwapStereo ? -1 : 1);

            AudioCueScheduler scheduler = combat.Scheduler;
            var cues = new AttackCues { IsLastHit = p.IsLastHit };
            if (scheduler != null)
            {
                if (p.PlaysTell1)
                {
                    CueMix tell1 = CueSpatializer.ForEnemy(dx, offset.magnitude, sideSign, spatial, attack.TellVolumeDb,
                        AttackDefinition.RandomPitch(attack.PitchVariation, _rng), attack.MinTellLowPassHz);
                    cues.Tell1 = scheduler.Schedule(VariantPicker.Pick(attack.Tell1Clips, ref _lastTell1, (float)_rng.NextDouble()),
                        p.ActiveTime - attack.LeadTimeSeconds, tell1);
                }
                CueMix tell2 = CueSpatializer.ForEnemy(dx, offset.magnitude, sideSign, spatial, attack.TellVolumeDb,
                    AttackDefinition.RandomPitch(attack.PitchVariation, _rng), attack.MinTellLowPassHz);
                cues.Tell2 = scheduler.Schedule(VariantPicker.Pick(attack.Tell2Clips, ref _lastTell2, (float)_rng.NextDouble()),
                    p.ActiveTime - attack.Tell2OffsetSeconds, tell2);
            }
            int facing = -(int)side; // toward the player, fixed for this attack
            IncomingAttack registered = null;
            registered = combat.Resolver.RegisterAttack(attack.ToSpec(), side, p.ActiveTime, p.LeadFromTell1, this,
                () => IsInReachAt(registered, PlayerCenterX));
            _attackFacing[registered] = facing;
            _live.Add(registered, cues);
        }

        private void OnJudged(JudgementRecord r)
        {
            if (!ReferenceEquals(r.Source, this)) return;

            bool isLastHit = true;
            for (int i = 0; i < _live.Count; i++)
                if (_live.AttackAt(i) == r.Attack) isLastHit = _live.PayloadAt(i).IsLastHit;

            // A Whiff (early press) carries the attack it was early for, but that attack is still
            // coming: it must stay live (body colour, stagger cancel). Only real results end it.
            _live.OnJudged(r);
            if (r.Attack != null && LiveAttackTracker<AttackCues>.EndsAttack(r.Result))
            {
                _aimX.Remove(r.Attack);
                _attackFacing.Remove(r.Attack);
            }

            switch (r.Result)
            {
                case CombatResult.Miss:
                    Debug.Log($"[{GetType().Name}] {name}: {r.Attack.Spec.Name} out of reach (miss).", this);
                    break;
                case CombatResult.Perfect:
                    Blocked?.Invoke(r);
                    OnPerfect(r, isLastHit);
                    break;
                case CombatResult.Partial:
                    Blocked?.Invoke(r);
                    OnPartial(r, isLastHit);
                    break;
                case CombatResult.Hit:
                    _vulnerability.OnHit();
                    if (combat.IsPlayerInvulnerable)
                    {
                        Debug.Log($"[{GetType().Name}] {name}: hit absorbed (Counter i-frames).", this);
                        break;
                    }
                    Debug.Log($"[{GetType().Name}] {name} hit the player for {r.Attack.Spec.Damage} ({r.Reason}).", this);
                    PlayerHit?.Invoke(r);
                    break;
            }
        }

        private void OnAnsweredRelay(JudgementRecord r)
        {
            if (ReferenceEquals(r.Source, this)) OnAnswered(r);
        }

        /// <summary>
        /// A press answered one of this enemy's attacks, at the press, before its reach check (the result may be a Miss).
        /// Default: nothing.
        /// </summary>
        protected virtual void OnAnswered(in JudgementRecord r)
        {
        }

        /// <summary>A Perfect on one of this enemy's attacks. Default: Stagger from the press time.</summary>
        protected virtual void OnPerfect(in JudgementRecord r, bool isLastHit) => BeginStagger(r.PressTime, isLastHit);

        /// <summary>A Partial (or a successful dodge) on one of this enemy's attacks. Default: Opening if last hit.</summary>
        protected virtual void OnPartial(in JudgementRecord r, bool isLastHit)
        {
            if (_vulnerability.OnPartialOrDodge(r.PressTime, isLastHit))
                Debug.Log($"[{GetType().Name}] {name} is open for {profile.Windows.OpeningSeconds:0.0} s.", this);
        }

        /// <summary>Called right after a Stagger started.</summary>
        protected virtual void OnStaggerStarted(double t)
        {
        }

        /// <summary>
        /// Starts a Stagger at <paramref name="t"/>, drops the rest of the combo when the profile says so, moves
        /// the rhythm past it and reports it (Stagger sound).
        /// </summary>
        protected void BeginStagger(double t, bool isLastHit)
        {
            if (!IsAlive) return;
            PerfectReaction reaction = _vulnerability.OnPerfect(t, isLastHit);
            bool interrupted = (reaction.CutsCombo || isLastHit) && CancelLive();
            _planner.OnStagger(t + reaction.StaggerSeconds, interrupted);
            combat.AttackTurns?.Release(this, Now); // a staggered enemy gives the turn back (GDD 5.6)
            Debug.Log($"[{GetType().Name}] {name} staggered for {reaction.StaggerSeconds:0.0#} s" +
                      (interrupted ? ", combo dropped." : "."), this);
            combat.ReportStagger(this);
            OnStaggerStarted(t);
        }

        /// <summary>Cancels every unresolved attack and its not-yet-started cues. Returns true if any.</summary>
        protected bool CancelLive()
        {
            AudioCueScheduler scheduler = combat != null ? combat.Scheduler : null;
            CombatResolver resolver = combat != null ? combat.Resolver : null;
            _aimX.Clear();
            _attackFacing.Clear();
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

        private void Die()
        {
            Debug.Log($"[{GetType().Name}] {name} died.", this);
            combat.ReportDeath(this);
            Died?.Invoke(this);
            gameObject.SetActive(false); // OnDisable cancels pending attacks and leaves the fight
        }
    }
}
