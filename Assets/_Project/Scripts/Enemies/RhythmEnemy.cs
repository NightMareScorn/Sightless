using System;
using System.Collections.Generic;
using Sightless.Audio;
using Sightless.Combat;
using Sightless.Core;
using UnityEngine;

namespace Sightless.Enemies
{
    /// <summary>
    /// A standing enemy that attacks on a fixed rhythm (GDD 5.6), shared by the Saber Bandit, the Spearman and
    /// the Dart Thrower. For every combo it schedules one Tell 1 at T − lead and a Tell 2 per hit at T − offset
    /// with PlayScheduled (GDD 3.1, tech doc §2.1), panned and attenuated by its offset from the player
    /// (GDD 3.3), and registers each hit with the <see cref="CombatResolver"/>.
    /// <para>
    /// Answers (GDD 2.4, 2.5, GD-09, DEV-28): Perfect on the last hit → Stagger (1.0 s), the first Strike into it is a
    /// Counter; Perfect on an earlier hit → blocked only (the "keng"), no Stagger, the combo goes on; Partial or a successful
    /// dodge of the last hit → Opening (0.6 s); Hit → nothing
    /// opens (the damage to the player is raised by <see cref="CombatDirector.PlayerHit"/>, DEV-08). A Strike outside a window
    /// deals normal damage (GDD v2.2; guarded only when the profile says so, the boss rule) and never interrupts, slows or
    /// reschedules anything: not the attack coming, not the next combo, not the turns. At 0 health the enemy dies inside that damage call (DEV-07 V1): it cancels its pending attacks and
    /// leaves the target list and the turns before the hit is even reported, so nothing else in the same frame (a Strike,
    /// the reflected darts) reaches it. Enabling it again respawns it at full health.
    /// </para>
    /// <para>
    /// Several enemies take turns (GDD 5.6, <see cref="AttackTokenScheduler"/> on the director, <see cref="EnemyTurns"/>):
    /// a combo is planned only once this enemy has the turn; with two or more enemies the turns, not the rhythm, say when.
    /// </para>
    /// <para>
    /// An attack is started only when it could land (DEV-25 D, E; <see cref="PlayerInStartRange"/>): a Saber or Spear with
    /// the player in its reach, Darts within 10 u in a straight line. Otherwise the enemy asks for no turn.
    /// </para>
    /// <para>
    /// Reach (GDD 2.3, 5.6; DEV-07 S3b): each attack is registered with a reach test the resolver asks once: at the
    /// press that answers it (T7), or at T when unanswered.
    /// A Front attack lands on the side the enemy faced when it was planned; a thrown attack is aimed at where the
    /// player stood at its Tell 1 (T2). Out of reach = Miss for both sides (no Hit, no window, no result sound).
    /// </para>
    /// Subclasses change what a Perfect or a Partial does (<see cref="OnPerfect"/>, <see cref="OnPartial"/>).
    /// The visual is a placeholder tinted by phase; it shows white ("revealed") only while staggered (GDD 4.1). Damage
    /// flushes the body red for 0.1 s (<see cref="HurtFlash"/>, DEV-26), on the placeholder and on a real sprite.
    /// </summary>
    public abstract class RhythmEnemy : MonoBehaviour, IStrikeTarget, IAttackSource
    {
        [SerializeField] private AttackDefinition attack;
        [SerializeField] private EnemyRhythm rhythm;
        [SerializeField] private EnemyCombatProfile profile;
        [SerializeField] private CombatDirector combat;

        [Tooltip("Added to the rhythm's first delay, so two enemies can alternate.")]
        [SerializeField, Min(0f)] private float phaseOffsetSeconds;

        [Tooltip("Tell 1 → T of the opener for this enemy only (s). 0 = the attack asset's lead time. The Prologue: 1.5 " +
                 "(LD-01 spec E).")]
        [SerializeField, Min(0f)] private float leadTimeOverrideSeconds;

        [Tooltip("Out of the fight: plans no combo, takes no turn, cannot be struck (LD-01: Prologue enemies wait until " +
                 "their beat; the right bandit of beat 6 while the Elder holds it). See SetHeld.")]
        [SerializeField] private bool held;

        [Header("Body (for the Strike reach)")]
        [SerializeField, Min(0.05f)] private float bodyHalfWidth = 0.4f;
        [SerializeField, Min(0.1f)] private float bodyHeight = 1.8f;

        [Header("Placeholder visual")]
        [SerializeField] private SpriteRenderer body;
        [Tooltip("Tint the body by attack phase (placeholder block). Off for a real sprite (ART-05: EnemyAnimationDriver).")]
        [SerializeField] private bool tintBody = true;
        [SerializeField] private Color idleColor = new Color32(0x6b, 0x64, 0x70, 0xff);
        [SerializeField] private Color windupColor = new Color32(0xc8, 0x8a, 0x3c, 0xff);
        [SerializeField] private Color swingColor = new Color32(0xd0, 0x3c, 0x3c, 0xff);
        [Tooltip("Shown only while staggered: the enemy is revealed (GDD 4.1). Being struck never shows it.")]
        [SerializeField] private Color staggerColor = new Color32(0xf0, 0xf0, 0xf0, 0xff);

        [Tooltip("Shared enemy feedback (DEV-26 E: the red flush when damaged). Empty = the built-in defaults.")]
        [OptionalReference]
        [SerializeField] private EnemyFeedbackConfig feedback;

        private struct AttackCues
        {
            public ScheduledCue Tell1;
            public ScheduledCue Tell2;
            public bool IsLastHit;
            public int Tell1Key; // in _tell1s; 0 = no Tell 1
            public int GlintKey; // in _glints; 0 = none
        }

        private readonly LiveAttackTracker<AttackCues> _live = new LiveAttackTracker<AttackCues>();
        private readonly Tell1Announcer<Tell1Info> _tell1s = new Tell1Announcer<Tell1Info>();
        private readonly List<Tell1Info> _tell1sDue = new List<Tell1Info>();
        private readonly Tell1Announcer<AttackGlintInfo> _glints = new Tell1Announcer<AttackGlintInfo>();
        private readonly List<AttackGlintInfo> _glintsDue = new List<AttackGlintInfo>();
        private readonly List<PlannedAttack> _planned = new List<PlannedAttack>();
        private readonly Dictionary<IncomingAttack, float> _aimX = new Dictionary<IncomingAttack, float>();
        private readonly Dictionary<IncomingAttack, int> _attackFacing = new Dictionary<IncomingAttack, int>();
        private readonly Dictionary<IncomingAttack, AttackDefinition> _attackDefs = new Dictionary<IncomingAttack, AttackDefinition>();
        private BoxCollider2D _playerBox;
        private ComboPlanner _planner;
        private EnemyHealth _health;
        private EnemyVulnerability _vulnerability;
        private EnemyDamage _damage;
        private System.Random _rng;
        private bool _loggedOutOfRange;
        private int _lastTell1 = -1;
        private int _lastTell2 = -1;
        private bool _started;
        private HurtFlash _flash;
        private bool _flashShown;
        private ScheduledCue _previewCue;
        private double _previewStart = double.NaN;
        private IEnemyAttackGate _gate;
        private double _lastPlannedActiveTime = double.NegativeInfinity;

        /// <summary>An attack from this enemy was answered (Perfect or Partial).</summary>
        public event Action<JudgementRecord> Blocked;
        /// <summary>This enemy reached 0 health.</summary>
        public event Action<RhythmEnemy> Died;
        /// <summary>
        /// <see cref="ResetToStart"/> put this enemy back where it started (room reset, the Prologue's beat reset). Raised
        /// after the move (and after it is switched on again when it was dead). DEV-25: the AI starts over.
        /// </summary>
        public event Action<RhythmEnemy> WasReset;
        /// <summary>A Strike or direct damage landed on this enemy (raised before <see cref="Died"/> on a killing hit).</summary>
        public event Action<StrikeOutcome> Struck;

        /// <summary>The attack this enemy uses.</summary>
        public AttackDefinition Attack => attack;

        /// <inheritdoc />
        public virtual AttackDefinition AttackOf(IncomingAttack a) => attack;
        /// <summary>Health and damage windows.</summary>
        public EnemyCombatProfile Profile => profile;
        /// <summary>When this enemy attacks and how many hits each combo has (DEV-28).</summary>
        public EnemyRhythm Rhythm => rhythm;
        /// <summary>Health (valid after Start).</summary>
        public EnemyHealth Health => _health;
        /// <summary>Damage windows (valid after Start).</summary>
        public EnemyVulnerability Vulnerability => _vulnerability;
        /// <summary>The combat director.</summary>
        protected CombatDirector Combat => combat;
        /// <summary>The combat director (read-only use: the Tell glint listens to its events).</summary>
        public CombatDirector Director => combat;
        /// <summary>Game-clock now (dsp seconds).</summary>
        protected double Now => combat != null && combat.Clock != null ? combat.Clock.Now : 0.0;
        /// <summary>Number of attacks registered and not yet judged.</summary>
        public int LiveAttackCount => _live.Count;
        /// <summary>The <paramref name="index"/>-th attack registered and not yet judged (read-only use: the animation).</summary>
        public IncomingAttack LiveAttackAt(int index) => _live.AttackAt(index);
        /// <summary>Game-clock now (dsp seconds); 0 without a combat director.</summary>
        public double GameTime => Now;

        /// <summary>
        /// The way the body faces (1 right, −1 left): the side of the attack coming while one is live, otherwise toward the
        /// player.
        /// </summary>
        public virtual int FacingDirection
        {
            get
            {
                if (_live.Count > 0 && _attackFacing.TryGetValue(_live.AttackAt(0), out int f)) return f;
                if (FacingOverride != 0) return FacingOverride;
                return PlayerCenterX < transform.position.x ? -1 : 1;
            }
        }

        /// <summary>
        /// The way to face when no attack is coming (1 right, −1 left), set every frame by the enemy's AI (DEV-25: the way it
        /// walks on patrol); 0 = toward the player. An attack coming still decides first.
        /// </summary>
        public int FacingOverride { get; set; }

        /// <summary>
        /// T of the last hit of the last combo planned (game clock; −∞ when none, or when the attacks were cancelled). The
        /// last hit actually planned, whatever the number of hits (DEV-25 Q4, DEV-28).
        /// </summary>
        public double LastPlannedActiveTime => _lastPlannedActiveTime;

        /// <summary>Tell 1 → T of the opener in use (s): the override when set, else the attack asset's.</summary>
        public float LeadTimeSeconds => leadTimeOverrideSeconds > 0f ? leadTimeOverrideSeconds
            : attack != null ? attack.LeadTimeSeconds : 0f;

        /// <summary>True while out of the fight (<see cref="SetHeld"/>).</summary>
        public bool IsHeld => held;

        /// <summary>Start time of the Tell 1 preview still pending or sounding, or NaN (<see cref="PlayTell1Preview"/>).</summary>
        public double Tell1PreviewStart => _previewStart;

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
        public bool TryReceiveStrike(StrikeKind kind, int damage, int ordinaryDamage, double activeTime,
            out StrikeOutcome outcome)
        {
            outcome = default;
            if (!isActiveAndEnabled || _damage == null) return false;
            if (!_damage.TryStrike(kind, damage, ordinaryDamage, activeTime, out outcome)) return false;
            Report(outcome, byStrike: true);
            return true;
        }

        /// <summary>
        /// Damage that ignores the windows (the Dart Thrower's own darts). Kills at 0. Returns false, doing nothing, when
        /// the enemy is dead already (V1).
        /// </summary>
        protected bool TakeDirectDamage(int amount)
        {
            if (!isActiveAndEnabled || _damage == null) return false;
            if (!_damage.TryTakeDirect(amount, Now, out StrikeOutcome outcome)) return false;
            Report(outcome, byStrike: false);
            return true;
        }

        /// <summary>A hit landed: a killing hit leaves the fight first (V1), then the hit and the death are reported.</summary>
        private void Report(StrikeOutcome outcome, bool byStrike)
        {
            _flash.OnDamaged(outcome, Now); // the red flush, never on a guarded Strike or the killing hit
            if (outcome.Killed) LeaveFight();
            combat.ReportStruck(this, outcome, byStrike);
            Struck?.Invoke(outcome);
            if (outcome.Killed) Die();
        }

        protected virtual void Awake()
        {
            // Deterministic per instance; pitch variants only (GDD 3.2: ±3%).
            _rng = new System.Random(name.GetHashCode());
            _flash = new HurtFlash(HurtFlashSeconds);
            _gate = GetComponent<IEnemyAttackGate>();
        }

        /// <summary>Feedback config in use (may be null: defaults).</summary>
        public EnemyFeedbackConfig Feedback => feedback;

        private float HurtFlashSeconds => feedback != null ? feedback.HurtFlashSeconds : EnemyFeedbackConfig.DEFAULT_HURT_FLASH_SECONDS;
        /// <summary>Glint lead before T (s, DEV-27): from the feedback config, the same for every attack.</summary>
        public float GlintLeadSeconds => feedback != null ? feedback.GlintLeadSeconds : EnemyFeedbackConfig.DEFAULT_GLINT_LEAD_SECONDS;

        private Color HurtFlashTint => feedback != null ? feedback.HurtFlashTint : EnemyFeedbackConfig.DefaultHurtFlashTint;

        /// <summary>True while the body flushes red after damage (DEV-26 E).</summary>
        public bool IsFlushingRed => _flash != null && _flash.IsOnAt(Now);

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
        public float PlayerHalfWidth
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
        public virtual bool IsInReachAt(IncomingAttack a, float playerX) => ReachAt(a, playerX).InReach;

        /// <inheritdoc />
        public virtual ReachReport ReachAt(IncomingAttack a, float playerX)
        {
            if (combat == null || combat.Player == null) return new ReachReport(0f, DefinitionOf(a).ReachUnits, false, true);
            int facing = a != null && _attackFacing.TryGetValue(a, out int f) ? f : (playerX < transform.position.x ? -1 : 1);
            float aimX = a != null && _aimX.TryGetValue(a, out float x) ? x : playerX;
            AttackDefinition def = DefinitionOf(a);
            return AttackReach.Report(def.ReachShape, def.ReachUnits, transform.position.x, facing,
                bodyHalfWidth, aimX, playerX, PlayerHalfWidth);
        }

        protected virtual void OnEnable()
        {
            if (combat == null) return;
            combat.Judged += OnJudged;
            combat.Answered += OnAnsweredRelay;
            combat.EnemyAttacksCancelled += OnAttacksCancelled;
            if (!held) combat.Register(this);
            if (_started) Respawn();
        }

        protected virtual void OnDisable()
        {
            if (combat == null) return;
            combat.Judged -= OnJudged;
            combat.Answered -= OnAnsweredRelay;
            combat.EnemyAttacksCancelled -= OnAttacksCancelled;
            CancelTell1Preview();
            LeaveFight();
        }

        /// <summary>Out of the target list and the turns, pending attacks cancelled (despawn or death). Idempotent.</summary>
        private void LeaveFight()
        {
            combat.Unregister(this);
            combat.AttackTurns?.Disengage(this, Now); // left the fight: no longer one of the N (U1)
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
            _damage = new EnemyDamage(_health, _vulnerability);
            StartRhythm();
            _started = true;
        }

        /// <summary>
        /// The player died (DEV-08 spec D): the attacks coming are cancelled without a judgement (tells not started yet
        /// are cancelled, one already sounding plays out), the turn is given back, and the rhythm waits for the hold after
        /// the respawn. Health, windows and a Stagger are kept.
        /// </summary>
        private void OnAttacksCancelled()
        {
            if (!_started) return;
            CancelLive();
            combat.AttackTurns?.Release(this, Now);
            _planner?.DelayUntil(combat.CombosHeldUntil);
        }

        /// <summary>
        /// Room reset (DEV-08 spec D, no Tea left): back at <paramref name="position"/> at full health with the rhythm
        /// restarted from now; a dead (inactive) enemy is switched on again, which respawns it the same way.
        /// </summary>
        public void ResetToStart(Vector3 position)
        {
            transform.position = position;
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true); // OnEnable → Respawn
                WasReset?.Invoke(this);
                return;
            }
            if (_started && combat != null)
            {
                CancelTell1Preview();
                LeaveFight();
                if (!held) combat.Register(this);
                Respawn();
            }
            WasReset?.Invoke(this);
        }

        /// <summary>
        /// Takes the enemy out of the fight (<paramref name="value"/> true) or brings it back (LD-01: Prologue enemies wait for
        /// their beat; the Elder holds the right bandit of beat 6). Held: out of the target list (a Strike passes through)
        /// and the turns, attacks coming and a Tell 1 preview cancelled, nothing planned. Released: back in, the rhythm
        /// restarted from now (its first delay), and still subject to the combo holds. Health is kept.
        /// </summary>
        public void SetHeld(bool value)
        {
            if (held == value) return;
            held = value;
            if (combat == null || !isActiveAndEnabled) return;
            if (held)
            {
                CancelTell1Preview();
                LeaveFight();
                return;
            }
            combat.Register(this);
            if (!_started) return;
            StartRhythm();
            _planner.DelayUntil(combat.CombosHeldUntil);
        }

        /// <summary>
        /// Plays this enemy's Tell 1 once at <paramref name="startTime"/> (game clock) without attacking (LD-01, GDD 5.2: the
        /// first meeting of each enemy type, before the Elder's TEACH lines). Same pan and distance as a real Tell 1, but
        /// no attack is registered (it cannot hit, nothing to answer) and <see cref="CombatDirector.Tell1Started"/> is not
        /// raised (no CALL). Cancelled if the enemy is disabled, held, or reset first. Returns the start time.
        /// </summary>
        public double PlayTell1Preview(double startTime)
        {
            CancelTell1Preview();
            if (attack == null || combat == null) return startTime;
            Transform player = combat.Player;
            Vector2 offset = player != null ? (Vector2)(transform.position - player.position) : Vector2.right;
            AudioCueScheduler scheduler = combat.Scheduler;
            if (scheduler != null)
                _previewCue = scheduler.Schedule( // the one-hit Tell 1 (DEV-28: "each turn is a thrust")
                    VariantPicker.Pick(attack.Tell1ClipsFor(1), ref _lastTell1, (float)_rng.NextDouble()),
                    startTime, TellMix(offset));
            _previewStart = startTime;
            Debug.Log($"[{GetType().Name}] {name}: Tell 1 preview at {startTime - Now:0.00} s (no attack).", this);
            return startTime;
        }

        private void CancelTell1Preview()
        {
            if (_previewCue.IsValid && combat != null && combat.Scheduler != null) combat.Scheduler.Cancel(_previewCue);
            _previewCue = default;
            _previewStart = double.NaN;
        }

        /// <summary>Full health, no window, rhythm restarted from now (enabled again after death or despawn).</summary>
        protected virtual void Respawn()
        {
            _health.Reset(profile.MaxHealth);
            _vulnerability.Reset();
            _flash.Reset();
            StartRhythm();
            _planner.DelayUntil(combat.CombosHeldUntil); // a room reset during the hold after a player respawn
        }

        private void StartRhythm()
        {
            // Hits per combo (DEV-28): seeded with the name, so the same enemy plays the same sequence on every run.
            _planner = new ComboPlanner(rhythm.CreatePicker(HitCountPicker.StableSeed(name)), rhythm.HitGapSeconds,
                rhythm.ComboIntervalSeconds, LeadTimeSeconds, rhythm.ScheduleAheadSeconds);
            _planner.Start(Now + rhythm.FirstActiveDelaySeconds + phaseOffsetSeconds);
        }

        protected virtual void Update()
        {
            if (_planner == null) return;
            _vulnerability.Settings = profile.Windows; // live tuning
            double now = Now;
            if (!double.IsNaN(_previewStart) && now > _previewStart + 2.0) _previewStart = double.NaN; // long over
            if (held) return;
            AnnounceTell1s(now);
            AnnounceGlints(now);
            CaptureAimPoints(now);
            // No new combo in a Stagger or an Opening (GDD v2.2 2.5: strike there without being hit back). Its Tell 1 waits
            // for the window to end instead of the whole combo being skipped.
            if (_vulnerability.StateAt(now) != VulnerabilityState.Normal)
            {
                _planner.DelayUntil(now + _vulnerability.RemainingAt(now));
                return;
            }
            if (!CanStartCombo) return;
            // After a player respawn no new Tell 1 for a while (DEV-08 spec D): not even planned until it could be in time.
            if (!combat.MayPlanCombo(now, rhythm.ScheduleAheadSeconds)) return;

            _planned.Clear();
            if (PlansItself)
            {
                // A boss that decides by itself when its next combo starts (DEV-15): no rhythm, no attack turns.
                if (PlanCombo(now, _planned))
                    foreach (PlannedAttack p in _planned)
                    {
                        PlanAttack(p);
                        if (p.ActiveTime > _lastPlannedActiveTime) _lastPlannedActiveTime = p.ActiveTime;
                    }
                return;
            }
            // Own rhythm, or attack turns (GDD 5.6, U1): with 2+ enemies the turns decide who attacks next.
            // In reach (DEV-25 D, E), and the AI is after the player (a patrolling enemy never attacks).
            bool withinRange = PlayerInStartRange && (_gate == null || _gate.MayStartAttack);
            EnemyTurnStep step = EnemyTurns.Step(combat.AttackTurns, this, _planner, now, rhythm.ScheduleAheadSeconds,
                withinRange, _planned);
            if (step == EnemyTurnStep.OutOfRange) LogOutOfRange(); // out of reach / too far to throw: asks for no turn
            else if (withinRange) _loggedOutOfRange = false;
            if (step == EnemyTurnStep.Planned)
            {
                foreach (PlannedAttack p in _planned)
                {
                    PlanAttack(p);
                    if (p.ActiveTime > _lastPlannedActiveTime) _lastPlannedActiveTime = p.ActiveTime;
                }
                LogTurn(now);
            }
        }

        /// <summary>
        /// Body colour (DEV-26 E). A placeholder block (<c>tintBody</c>) shows its debug phase colour, replaced by the red
        /// flush for a moment after damage; a real sprite keeps its own colour (white) and only gets the red multiplied on,
        /// and is not touched otherwise. The Tell glint has its own renderer and is never tinted.
        /// </summary>
        protected virtual void LateUpdate()
        {
            if (body == null || combat == null || combat.Clock == null || _vulnerability == null) return;
            double now = Now;
            _flash.Seconds = HurtFlashSeconds; // live tuning
            bool on = _flash.IsOnAt(now);
            if (!tintBody && !on && !_flashShown) return;
            Color baseColor = tintBody ? BodyColor(now) : Color.white;
            body.color = HurtFlash.Compose(baseColor, HurtFlashTint, on, replace: tintBody);
            _flashShown = on;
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

        /// <summary>
        /// False while something of this enemy's own must finish before it may take a turn (the Dart Thrower's reflected
        /// darts in flight: their Stagger would cancel the combo). Default: true.
        /// </summary>
        protected virtual bool CanStartCombo => true;

        /// <summary>
        /// True when this enemy may start an attack on the player now (DEV-25 D, E; <see cref="AttackReach.CanStart"/>): a
        /// blade or a spear only with the player in its reach, a thrown attack within its straight-line maximum range.
        /// Otherwise it asks for no turn (<see cref="EnemyTurnStep.OutOfRange"/>).
        /// </summary>
        public bool PlayerInStartRange
        {
            get
            {
                if (combat == null || combat.Player == null || attack == null) return true;
                var enemyCentre = new Vector2(transform.position.x, transform.position.y + bodyHeight * 0.5f);
                return AttackReach.CanStart(attack.ReachShape, attack.ReachUnits, attack.MaxRangeUnits, enemyCentre,
                    PlayerCenter, bodyHalfWidth, PlayerHalfWidth);
            }
        }

        /// <summary>Default height of the player's body centre above its feet without a BoxCollider2D (u).</summary>
        private const float DEFAULT_PLAYER_CENTRE_HEIGHT = 0.8f;

        /// <summary>The player's body centre (its BoxCollider2D's centre), or this enemy's position when there is no player.</summary>
        public Vector2 PlayerCenter
        {
            get
            {
                Transform p = combat != null ? combat.Player : null;
                if (p == null) return transform.position;
                if (_playerBox == null) _playerBox = p.GetComponent<BoxCollider2D>();
                Vector2 offset = _playerBox != null ? _playerBox.offset : new Vector2(0f, DEFAULT_PLAYER_CENTRE_HEIGHT);
                return (Vector2)p.position + offset;
            }
        }

        /// <summary>Console line for each turn the attack turns give (V2: shows which turn of the block this is).</summary>
        private void LogTurn(double now)
        {
            AttackTokenScheduler turns = combat.AttackTurns;
            if (turns == null || !turns.DecidesTurns || _planned.Count == 0) return;
            var names = new List<string>(turns.Block.Count);
            foreach (object e in turns.Block) names.Add(e is IStrikeTarget t ? t.DisplayName : e?.ToString());
            double tell1 = _planned[0].ActiveTime - _planned[0].LeadFromTell1;
            Debug.Log($"[Turns] {name} attacks, Tell 1 in {tell1 - now:0.00} s. {CombatDebugReadout.TurnsLine(names, turns.BlockPosition)}",
                this);
        }

        private void LogOutOfRange()
        {
            if (_loggedOutOfRange) return;
            _loggedOutOfRange = true;
            string why = attack.ReachShape == AttackReachShape.AroundAimPoint
                ? $"farther than {attack.MaxRangeUnits:0.#} u"
                : $"out of its {attack.ReachUnits:0.#} u reach";
            Debug.Log($"[{GetType().Name}] {name}: player {why}, no turn.", this);
        }

        /// <summary>
        /// Raises <see cref="CombatDirector.Tell1Started"/> for every Tell 1 whose cue has started by
        /// <paramref name="now"/> (DEV-06 spec D: when the sound begins, at most one frame late).
        /// </summary>
        private void AnnounceTell1s(double now)
        {
            _tell1sDue.Clear();
            if (_tell1s.TakeDue(now, _tell1sDue) == 0) return;
            foreach (Tell1Info info in _tell1sDue) combat.ReportTell1(info);
        }

        /// <summary>
        /// Raises <see cref="CombatDirector.AttackGlintDue"/> for every live attack whose glint moment (T − lead) has come by
        /// <paramref name="now"/> (DEV-27; same timing rule as Tell 1).
        /// </summary>
        private void AnnounceGlints(double now)
        {
            if (combat == null) return;
            _glintsDue.Clear();
            if (_glints.TakeDue(now, _glintsDue) == 0) return;
            foreach (AttackGlintInfo info in _glintsDue) combat.ReportAttackGlint(info);
        }

        /// <summary>
        /// A thrown attack is aimed at where the player stands at its Tell 1 (T2); a later throw of the same combo when the
        /// throw before it lands (DEV-28 Q3).
        /// </summary>
        private void CaptureAimPoints(double now)
        {
            for (int i = 0; i < _live.Count; i++)
            {
                IncomingAttack a = _live.AttackAt(i);
                if (DefinitionOf(a).ReachShape != AttackReachShape.AroundAimPoint) continue;
                if (!_aimX.ContainsKey(a) && now >= AimTimeOf(a)) _aimX[a] = PlayerCenterX;
            }
        }

        /// <summary>
        /// True for an enemy that decides by itself when a combo starts (the Gatekeeper, DEV-15): <see cref="Update"/> then asks
        /// <see cref="PlanCombo"/> instead of the rhythm and the attack turns. Default: false.
        /// </summary>
        protected virtual bool PlansItself => false;

        /// <summary>
        /// Called every frame the enemy may start a combo (<see cref="PlansItself"/>): add the hits of a combo to
        /// <paramref name="output"/> (Tell 1 no earlier than <see cref="RhythmEnemy.ScheduleAheadSeconds"/> from now) and return
        /// true, or return false.
        /// </summary>
        protected virtual bool PlanCombo(double now, List<PlannedAttack> output) => false;

        /// <summary>The attack definition of one planned hit: its reach, Tell 2 clips, damage and response. Default: the enemy's own.</summary>
        protected virtual AttackDefinition AttackFor(in PlannedAttack p) => attack;

        /// <summary>
        /// When a thrown attack takes its aim (game clock): the first hit at its Tell 1, a later one when the hit before it
        /// lands (DEV-28 Q3), unless an enemy with its own gaps says otherwise.
        /// </summary>
        protected virtual double AimTimeOf(IncomingAttack a) =>
            AttackReach.AimTime(a.ActiveTime, a.LeadTime, a.HitIndex, rhythm.HitGapSeconds);

        /// <summary>The definition an attack registered by this enemy uses (its own when it mixes hits).</summary>
        protected AttackDefinition DefinitionOf(IncomingAttack a) =>
            a != null && _attackDefs.TryGetValue(a, out AttackDefinition d) ? d : attack;

        /// <summary>How far ahead of its Tell 1 a combo is planned (s).</summary>
        protected float ScheduleAheadSeconds => rhythm != null ? rhythm.ScheduleAheadSeconds : 0.1f;

        /// <summary>The placeholder body renderer (may be null).</summary>
        protected SpriteRenderer Body => body;

        private void PlanAttack(in PlannedAttack p)
        {
            Transform player = combat.Player;
            Vector2 offset = player != null ? (Vector2)(transform.position - player.position) : Vector2.right;
            CombatSide side = CombatSides.FromOffset(offset.x);
            float lead = LeadTimeSeconds;
            AttackDefinition atk = AttackFor(p);

            AudioCueScheduler scheduler = combat.Scheduler;
            var cues = new AttackCues { IsLastHit = p.IsLastHit };
            if (scheduler != null)
            {
                if (p.PlaysTell1) // DEV-28: the Tell 1 of a combo tells how many hits come
                    cues.Tell1 = scheduler.Schedule(
                        VariantPicker.Pick(attack.Tell1ClipsFor(p.ComboHits), ref _lastTell1, (float)_rng.NextDouble()),
                        p.ActiveTime - lead, TellMix(offset));
                cues.Tell2 = scheduler.Schedule(VariantPicker.Pick(atk.Tell2Clips, ref _lastTell2, (float)_rng.NextDouble()),
                    p.ActiveTime - atk.Tell2OffsetSeconds, TellMix(offset, atk));
            }
            if (p.PlaysTell1)
            {
                double tell1Start = cues.Tell1.IsValid ? cues.Tell1.StartTime : p.ActiveTime - lead;
                cues.Tell1Key = _tell1s.Add(tell1Start, new Tell1Info(this, atk.ToSpec(), side, tell1Start));
            }
            if (p.Index == 0) // DEV-28: the eye says when the combo starts, only on its first hit
            {
                double glint = p.ActiveTime - GlintLeadSeconds;
                cues.GlintKey = _glints.Add(glint,
                    new AttackGlintInfo(this, atk.ToSpec(), side, glint, p.ActiveTime, p.IsLastHit));
            }
            int facing = -(int)side; // toward the player, fixed for this attack
            IncomingAttack registered = null;
            registered = combat.Resolver.RegisterAttack(atk.ToSpec(), side, p.ActiveTime, p.LeadFromTell1, this,
                () => IsInReachAt(registered, PlayerCenterX), p.ComboHits, p.Index);
            _attackFacing[registered] = facing;
            _attackDefs[registered] = atk;
            _live.Add(registered, cues);
        }

        /// <summary>Pan, distance and pitch of one tell from an enemy at <paramref name="offset"/> from the player (GDD 3.3).</summary>
        private CueMix TellMix(Vector2 offset) => TellMix(offset, attack);

        private CueMix TellMix(Vector2 offset, AttackDefinition atk)
        {
            CombatAudioConfig cfg = combat.AudioConfig;
            SpatialAudioSettings spatial = cfg != null ? cfg.Spatial : SpatialAudioSettings.GddDefault;
            float dx = cfg != null && cfg.SwapStereo ? -offset.x : offset.x;
            int sideSign = (int)CombatSides.FromOffset(offset.x) * (cfg != null && cfg.SwapStereo ? -1 : 1);
            return CueSpatializer.ForEnemy(dx, offset.magnitude, sideSign, spatial, atk.TellVolumeDb,
                atk.BasePitch * AttackDefinition.RandomPitch(atk.PitchVariation, _rng), atk.MinTellLowPassHz);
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
                _attackDefs.Remove(r.Attack);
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
                        Debug.Log($"[{GetType().Name}] {name}: hit absorbed (player invulnerable).", this);
                        break;
                    }
                    Debug.Log($"[{GetType().Name}] {name} hit the player for {r.Attack.Spec.Damage} ({r.Reason}).", this);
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
            if (!reaction.Staggers)
            {
                // DEV-28: a Perfect before the last hit only blocks; no Stagger sound, the turn is kept, the combo goes on.
                Debug.Log($"[{GetType().Name}] {name}: Perfect on a hit before the last, blocked, the combo goes on.", this);
                return;
            }
            bool interrupted = (reaction.CutsCombo || isLastHit) && CancelLive();
            _planner.OnStagger(t + reaction.StaggerSeconds, interrupted);
            AttackTokenScheduler turns = combat.AttackTurns;
            turns?.Release(this, Now); // a staggered enemy gives the turn back (GDD 5.6); the block is kept (V2)
            turns?.RestUntil(this, t + reaction.StaggerSeconds); // its own next turn: after the Stagger + the gap
            string next = turns != null && turns.DecidesTurns
                ? turns.NextInBlock is IStrikeTarget n ? $" Next turn: {n.DisplayName}." : " Next turn: a new block."
                : string.Empty;
            Debug.Log($"[{GetType().Name}] {name} staggered for {reaction.StaggerSeconds:0.0#} s" +
                      (interrupted ? ", combo dropped." : ".") + next, this);
            combat.ReportStagger(this);
            OnStaggerStarted(t);
        }

        /// <summary>Cancels every unresolved attack and its not-yet-started cues. Returns true if any.</summary>
        protected bool CancelLive()
        {
            AudioCueScheduler scheduler = combat != null ? combat.Scheduler : null;
            CombatResolver resolver = combat != null ? combat.Resolver : null;
            // A glint whose moment came this frame, before Update announced it, is still shown: the attack was live then (Q9).
            AnnounceGlints(Now);
            _aimX.Clear();
            _attackFacing.Clear();
            _attackDefs.Clear();
            _lastPlannedActiveTime = double.NegativeInfinity; // nothing of it lands any more
            return _live.CancelAll((a, cues) =>
            {
                if (scheduler != null)
                {
                    scheduler.Cancel(cues.Tell1);
                    scheduler.Cancel(cues.Tell2);
                }
                if (cues.Tell1Key != 0) _tell1s.Cancel(cues.Tell1Key);
                if (cues.GlintKey != 0) _glints.Cancel(cues.GlintKey);
                resolver?.CancelAttack(a);
            });
        }

        private void Die()
        {
            Debug.Log($"[{GetType().Name}] {name} died.", this);
            combat.ReportDeath(this);
            Died?.Invoke(this);
            gameObject.SetActive(false); // already out of the fight (LeaveFight); OnDisable repeats it harmlessly
        }
    }
}
