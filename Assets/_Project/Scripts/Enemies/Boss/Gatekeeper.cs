using System.Collections.Generic;
using Sightless.Combat;
using Sightless.Core;
using UnityEngine;

namespace Sightless.Enemies
{
    /// <summary>
    /// The Gatekeeper, boss of Area 1 (GDD 5.7; DEV-15). It is a <see cref="RhythmEnemy"/> whose combos are chosen from the
    /// weighted pattern list (<see cref="GatekeeperPatterns"/>) and laid out by <see cref="GatekeeperTimings"/>; each hit has
    /// its own <see cref="AttackDefinition"/> (Slash, Thrust, Darts, Heavy). It plans nothing on a rhythm: after a combo it
    /// rests (1.2 s, 0.8 s under half health), walks or backs away to the distance the next opener needs
    /// (<see cref="GatekeeperPositioning"/>), then plays Tell 1.
    /// <list type="bullet">
    /// <item>Heavy needs a Dodge (a Parry on it is a Hit, 40 damage); a Perfect Dodge staggers it, a Partial opens it.</item>
    /// <item>Darts are reflected by a Perfect Parry like the Dart Thrower's; they flinch (0.5 s, the combo goes on) or stagger
    /// it (1.0 s, last hit) when they arrive.</item>
    /// <item>Between two combos the first 0.6 s of the rest is an Opening (Strikes deal damage); the rest of the gap and the
    /// approach walk guard. A Strike outside Stagger and Opening is guarded (0, the Block sprite). Three guarded Strikes
    /// within 1 s (counted after that Opening, until the next Tell 1) make it back away 3 u and open its next combo with Darts.</item>
    /// </list>
    /// The fight does not start until <see cref="BeginFight"/> (the arena door, <see cref="GatekeeperEncounter"/>).
    /// </summary>
    public sealed class Gatekeeper : DartThrower
    {
        /// <summary>Where the boss is in its loop.</summary>
        public enum FightPhase
        {
            /// <summary>The fight has not started: it stands and guards.</summary>
            Waiting = 0,
            /// <summary>Between two combos: stands still.</summary>
            Resting = 1,
            /// <summary>Walking or backing away to where the next opener needs it.</summary>
            Positioning = 2,
            /// <summary>Tell 1 played: the combo is on its way.</summary>
            Combo = 3,
        }

        [Header("Hits (the base attack is the Slash)")]
        [SerializeField] private AttackDefinition thrust;
        [SerializeField] private AttackDefinition dartsAttack;
        [Tooltip("Dangerous: Dodge only, 40 damage. Its own asset so AUD-06 can swap one clip.")]
        [SerializeField] private AttackDefinition heavy;

        [Header("Arena (body centre limits, inside the walls)")]
        [SerializeField] private float arenaMinX = 404.8f;
        [SerializeField] private float arenaMaxX = 421.2f;

        [Header("Feel")]
        [Tooltip("The Block sprite after a guarded Strike (s).")]
        [SerializeField, Min(0f)] private float blockSeconds = 0.2f;

        private GatekeeperPatternPicker _picker;
        private int _nextPattern;
        private FightPhase _phase = FightPhase.Waiting;
        private double _restUntil;
        private GatekeeperCombo _combo;
        private readonly List<GatekeeperStep> _steps = new List<GatekeeperStep>();
        private GatekeeperStep _active;
        private float _activeFrom, _activeTo;
        private bool _hasActive;
        private bool _evadePending;
        private bool _tellAfterMove;
        private bool _backsteppedThisApproach;
        private bool _walkingToDarts;
        private double _lastMoveAt = double.NegativeInfinity;
        private double _lastGuardedAt = double.NegativeInfinity;
        private readonly GuardedStrikeTracker _guard = new GuardedStrikeTracker();
        private bool _heavyQueued;

        /// <summary>The phase of the fight.</summary>
        public FightPhase Phase => _phase;
        /// <summary>True once <see cref="BeginFight"/> was called (until a reset).</summary>
        public bool FightStarted => _phase != FightPhase.Waiting;
        /// <summary>The next pattern (valid after the fight started).</summary>
        public GatekeeperPattern NextPattern => _picker.Pattern(_nextPattern);
        /// <summary>When the rest between combos ends (game clock); meaningful while <see cref="FightPhase.Resting"/>.</summary>
        public double RestUntil => _restUntil;
        /// <summary>Makes pattern <paramref name="index"/> of <see cref="GatekeeperPatterns.All"/> the next combo (debug, tests).</summary>
        public void ForceNextPattern(int index) => _nextPattern = index;
        /// <summary>
        /// Start of the Stagger a Perfect Dodge of the Heavy gave (game clock, −∞ if none): the animation shows the chop land
        /// before the Stagger, which starts at the press, up to 0.22 s before the blow.
        /// </summary>
        public double HeavyDodgedAt { get; private set; } = double.NegativeInfinity;
        /// <summary>The combo on its way or last played (null before the first).</summary>
        public GatekeeperCombo CurrentCombo => _combo;
        /// <summary>Game-clock time of the last guarded Strike (−∞ if none): the Block sprite.</summary>
        public double LastGuardedAt => _lastGuardedAt;
        /// <summary>How long the Block sprite shows (s).</summary>
        public float BlockSeconds => blockSeconds;
        /// <summary>The scripted step under way now (a backstep or a lunge), or null.</summary>
        public GatekeeperStep? ActiveStep => _hasActive ? _active : (GatekeeperStep?)null;
        /// <summary>True while it walks, lunges or backs away, and a moment after (the Walk sprite).</summary>
        public bool IsMoving(double now) => now - _lastMoveAt < 0.12;
        /// <summary>Left and right limits of the body centre (u).</summary>
        public Vector2 ArenaLimits => new Vector2(arenaMinX, arenaMaxX);

        /// <summary>Sets the arena limits (builders, tests).</summary>
        public void SetArena(float minX, float maxX)
        {
            arenaMinX = minX;
            arenaMaxX = maxX;
        }

        /// <summary>Sets the three hit definitions beside the base one (tests).</summary>
        public void SetHits(AttackDefinition thrustAttack, AttackDefinition dartsAttackDef, AttackDefinition heavyAttack)
        {
            thrust = thrustAttack;
            dartsAttack = dartsAttackDef;
            heavy = heavyAttack;
        }

        /// <summary>
        /// Which hit an attack registered by this boss is, also after it was judged: a Perfect is handled then, and only a Darts
        /// hit is sent back (AUD-06 fix).
        /// </summary>
        public GatekeeperHit KindOf(IncomingAttack a)
        {
            AttackDefinition d = AttackOf(a);
            if (d != null && d == heavy) return GatekeeperHit.Heavy;
            if (d != null && d == dartsAttack) return GatekeeperHit.Darts;
            if (d != null && d == thrust) return GatekeeperHit.Thrust;
            return GatekeeperHit.Slash;
        }

        /// <summary>The asset of one of its hits, found by the name its spec carries (still known after the hit was judged).</summary>
        public override AttackDefinition AttackOf(IncomingAttack a)
        {
            if (a == null) return Attack;
            if (IsNamed(thrust, a)) return thrust;
            if (IsNamed(dartsAttack, a)) return dartsAttack;
            return IsNamed(heavy, a) ? heavy : Attack;
        }

        private static bool IsNamed(AttackDefinition d, IncomingAttack a) => d != null && d.AttackName == a.Spec.Name;

        /// <inheritdoc />
        protected override bool PlansItself => true;

        /// <inheritdoc />
        protected override AttackDefinition AttackFor(in PlannedAttack p)
        {
            AttackDefinition d = null;
            switch ((GatekeeperHit)p.Kind)
            {
                case GatekeeperHit.Thrust: d = thrust; break;
                case GatekeeperHit.Darts: d = dartsAttack; break;
                case GatekeeperHit.Heavy: d = heavy; break;
            }
            return d != null ? d : Attack;
        }

        /// <inheritdoc />
        protected override bool ReflectsPerfectOn(IncomingAttack attack) => KindOf(attack) == GatekeeperHit.Darts;

        /// <inheritdoc />
        protected override bool IsThrownAttack(IncomingAttack attack) => KindOf(attack) == GatekeeperHit.Darts;

        /// <summary>A Darts hit after the first aims when the hit before it lands (a gap of 0.9 s).</summary>
        protected override double AimTimeOf(IncomingAttack a) =>
            a.HitIndex <= 0 ? a.ActiveTime - a.LeadTime : a.ActiveTime - GatekeeperTimings.DARTS_LAST_GAP;

        protected override void Awake()
        {
            base.Awake();
            Struck += OnStruckByPlayer;
        }

        private void OnDestroy() => Struck -= OnStruckByPlayer;

        protected override void Start()
        {
            base.Start();
            _picker = new GatekeeperPatternPicker(HitCountPicker.StableSeed(name));
            _nextPattern = _picker.Next();
        }

        /// <summary>Back to the start of the fight: full health (RhythmEnemy), standing guard, the pattern list started over.</summary>
        protected override void Respawn()
        {
            base.Respawn();
            ResetFightState();
        }

        /// <summary>Shortest lunge resumed after a flinch, and the least time it leaves before the blow (s).</summary>
        private const double MIN_LUNGE_SECONDS = 0.05;

        private const int PLAYTEST_HEAVY = 6;       // Slash, Heavy
        private const int PLAYTEST_DARTS_HEAVY = 9; // Darts, Slash, Heavy

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Sets a living boss to a nonlethal HP target using the enemy health and damage pipeline.</summary>
        public bool SetHealthForPlaytest(int target)
        {
            if (!FightStarted || !IsAlive || target < 1 || target > Health.Max) return false;
            if (Health.Current < target) Health.Reset();
            return Health.Current == target || TakeDirectDamage(Health.Current - target);
        }

        /// <summary>True while a Heavy asked for by <see cref="QueueHeavyForPlaytest"/> has not been played.</summary>
        public bool HeavyQueued => _heavyQueued;

        /// <summary>
        /// The next combo ends with a Heavy (Slash, Heavy; Darts, Slash, Heavy after a backstep-evade, which must open with
        /// Darts). A combo under way is not touched.
        /// </summary>
        public bool QueueHeavyForPlaytest()
        {
            if (!FightStarted || !IsAlive) return false;
            _heavyQueued = true;
            ForceNextPattern(_tellAfterMove ? PLAYTEST_DARTS_HEAVY : PLAYTEST_HEAVY);
            return true;
        }
#endif

        private void ResetFightState()
        {
            _phase = FightPhase.Waiting;
            _steps.Clear();
            _hasActive = false;
            _evadePending = false;
            _tellAfterMove = false;
            _combo = null;
            _guard.Clear();
            _lastGuardedAt = double.NegativeInfinity;
            HeavyDodgedAt = double.NegativeInfinity;
            _heavyQueued = false;
            _picker = new GatekeeperPatternPicker(HitCountPicker.StableSeed(name));
            _nextPattern = _picker.Next();
        }

        /// <summary>The fight starts: it goes to its first combo at once (no rest before the first).</summary>
        public void BeginFight()
        {
            if (_picker == null) return;
            _phase = FightPhase.Positioning;
            _backsteppedThisApproach = false;
            _walkingToDarts = false;
        }

        /// <summary>Puts the boss back at <paramref name="position"/> as it stands at the start of the fight, not started.</summary>
        public void ResetFight(Vector3 position)
        {
            ResetToStart(position);
            ResetFightState();
        }

        private void OnStruckByPlayer(StrikeOutcome outcome)
        {
            if (!outcome.Guarded) return;
            double now = Now;
            _lastGuardedAt = now;
            if (_phase != FightPhase.Resting && _phase != FightPhase.Positioning) return; // only between combos
            if (_guard.Record(now))
            {
                _evadePending = true;
                Debug.Log($"[Gatekeeper] {name}: three guarded Strikes within 1 s, backstep-evade.", this);
            }
        }

        /// <inheritdoc />
        protected override void OnPerfect(in JudgementRecord r, bool isLastHit)
        {
            if (heavy != null && AttackOf(r.Attack) == heavy) HeavyDodgedAt = r.PressTime;
            base.OnPerfect(r, isLastHit);
        }

        protected override void OnStaggerStarted(double t)
        {
            base.OnStaggerStarted(t);
            // Its own darts came back during the lunge that follows them: it closes in after the flinch, or the blows still to
            // come would hit the air.
            if (_hasActive && _active.Kind == GatekeeperStepKind.Lunge && _phase == FightPhase.Combo && LiveAttackCount > 0)
            {
                double from = Vulnerability.StaggerEnd;
                double left = LiveAttackAt(0).ActiveTime - from - MIN_LUNGE_SECONDS;
                _steps.Insert(0, new GatekeeperStep(GatekeeperStepKind.Lunge, from,
                    System.Math.Max(MIN_LUNGE_SECONDS, System.Math.Min(GatekeeperTimings.LUNGE_SECONDS, left))));
            }
            _hasActive = false; // a flinch stops a step in the middle; the ones still to come are kept
        }

        protected override void Update()
        {
            TickSteps(Now);
            base.Update();
        }

        // ---------- planning ----------

        /// <inheritdoc />
        protected override bool PlanCombo(double now, List<PlannedAttack> output)
        {
            if (_picker == null || _phase == FightPhase.Waiting || !IsAlive) return false;

            if (_phase == FightPhase.Combo)
            {
                if (LiveAttackCount > 0) return false;
                // The combo is over (or was cancelled: the player died). Rest from its last hit.
                double start = _combo != null ? System.Math.Min(now, _combo.LastActiveTime) : now;
                _phase = FightPhase.Resting;
                _restUntil = start + GatekeeperTimings.RestSeconds(Health.Current, Health.Max);
                Vulnerability.OpenFor(start, GatekeeperTimings.GAP_OPENING_SECONDS); // open first, guarded for the rest of the gap
                _steps.Clear();
                _hasActive = false;
                _guard.Clear();
            }

            if (_phase == FightPhase.Resting)
            {
                if (!_evadePending && now < _restUntil - 1e-9) return false;
                _phase = FightPhase.Positioning;
                _backsteppedThisApproach = false;
                _walkingToDarts = false;
            }

            // Positioning
            if (_hasActive) return false; // a backstep under way
            if (_evadePending)
            {
                _evadePending = false;
                _guard.Clear();
                _tellAfterMove = true;
                _nextPattern = _picker.NextDartsOpener(); // after the backstep it opens with Darts
                if (_heavyQueued) _nextPattern = PLAYTEST_DARTS_HEAVY;
                BeginStep(new GatekeeperStep(GatekeeperStepKind.Backstep, now, GatekeeperTimings.BACKSTEP_SECONDS), now);
                return false;
            }
            if (!_tellAfterMove)
            {
                GatekeeperMove move = Decide();
                if (move == GatekeeperMove.Backstep && _backsteppedThisApproach) move = GatekeeperMove.Ready; // cornered
                if (move == GatekeeperMove.Backstep)
                {
                    _backsteppedThisApproach = true;
                    BeginStep(new GatekeeperStep(GatekeeperStepKind.Backstep, now, GatekeeperTimings.BACKSTEP_SECONDS), now);
                    return false;
                }
                if (move == GatekeeperMove.Walk)
                {
                    WalkTowardPlayer();
                    _walkingToDarts = NextPattern.OpensWithDarts;
                    return false;
                }
            }
            _tellAfterMove = false;
            _walkingToDarts = false;

            // Ready: Tell 1 now (planned one schedule-ahead early, so the cues can be handed to PlayScheduled).
            GatekeeperCombo combo = GatekeeperTimings.Layout(NextPattern, now + ScheduleAheadSeconds);
            output.AddRange(combo.Attacks);
            _combo = combo;
            _steps.Clear();
            _steps.AddRange(combo.Steps);
            _phase = FightPhase.Combo;
            _heavyQueued = false;
            _nextPattern = _picker.Next();
            Debug.Log($"[Gatekeeper] {name}: combo of {combo.Attacks.Count} ({Describe(combo)}), Tell 1 in " +
                      $"{ScheduleAheadSeconds:0.00} s; next pattern #{_nextPattern + 1}.", this);
            return true;
        }

        private static string Describe(GatekeeperCombo c)
        {
            var parts = new List<string>(c.Attacks.Count);
            foreach (PlannedAttack a in c.Attacks) parts.Add(((GatekeeperHit)a.Kind).ToString());
            return string.Join(", ", parts);
        }

        private GatekeeperMove Decide()
        {
            Vector2 centre = new Vector2(transform.position.x, transform.position.y + BodyHeight * 0.5f);
            Vector2 player = PlayerCenter;
            bool canStart = AttackReach.CanStart(AttackReachShape.Front, GatekeeperPositioning.MELEE_REACH, 0f, centre, player,
                BodyHalfWidth, PlayerHalfWidth);
            return GatekeeperPositioning.Decide(NextPattern.OpensWithDarts, canStart, Mathf.Abs(player.x - centre.x),
                _walkingToDarts);
        }

        private void WalkTowardPlayer()
        {
            Vector3 p = transform.position;
            int toward = PlayerCenter.x < p.x ? -1 : 1;
            float x = Mathf.Clamp(p.x + toward * GatekeeperPositioning.WALK_SPEED * Time.deltaTime, arenaMinX, arenaMaxX);
            transform.position = new Vector3(x, p.y, p.z);
            _lastMoveAt = Now;
        }

        // ---------- scripted steps ----------

        private void TickSteps(double now)
        {
            if (_phase == FightPhase.Combo)
                for (int i = 0; i < _steps.Count; i++)
                {
                    if (now < _steps[i].Start - 1e-9 || _hasActive) continue;
                    GatekeeperStep s = _steps[i];
                    _steps.RemoveAt(i);
                    BeginStep(s, now);
                    break;
                }
            if (!_hasActive) return;
            Vector3 p = transform.position;
            float x = GatekeeperPositioning.StepAt(_active, now, _activeFrom, _activeTo);
            transform.position = new Vector3(x, p.y, p.z);
            _lastMoveAt = now;
            if (now >= _active.Start + _active.Seconds - 1e-9) _hasActive = false;
        }

        private void BeginStep(GatekeeperStep step, double now)
        {
            Vector3 p = transform.position;
            float playerX = PlayerCenter.x;
            int toward = playerX < p.x ? -1 : 1;
            _activeFrom = p.x;
            _activeTo = step.Kind == GatekeeperStepKind.Backstep
                ? GatekeeperPositioning.BackstepTarget(p.x, toward, GatekeeperTimings.BACKSTEP_DISTANCE, arenaMinX, arenaMaxX)
                : GatekeeperPositioning.LungeTarget(p.x, playerX, GatekeeperTimings.LUNGE_DISTANCE, arenaMinX, arenaMaxX);
            _active = new GatekeeperStep(step.Kind, now, step.Seconds);
            _hasActive = true;
        }
    }
}
