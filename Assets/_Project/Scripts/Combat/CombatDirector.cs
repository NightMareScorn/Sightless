using System;
using System.Collections.Generic;
using Sightless.Audio;
using Sightless.Core.Timing;
using Sightless.Settings;
using UnityEngine;

namespace Sightless.Combat
{
    /// <summary>
    /// Scene owner of combat for one room: takes the shared <see cref="DspGameClock"/>, creates the
    /// <see cref="CombatResolver"/>, hands the clock to the <see cref="AudioCueScheduler"/>, ticks the
    /// resolver each frame and re-raises its judgements. Enemies and the player's input glue find
    /// everything they need here (dependency injection by serialized reference, no singletons).
    ///
    /// Runs late in the frame so enemy planning and input delivered this frame are seen before
    /// unanswered attacks are expired.
    /// </summary>
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    public sealed class CombatDirector : MonoBehaviour
    {
        [Tooltip("The shared DEV-04 clock (also assigned to the InputReader). If empty, one on this GameObject is used or added.")]
        [SerializeField] private DspGameClock clock;
        [SerializeField] private CombatJudgementConfig judgementConfig;
        [SerializeField] private CombatAudioConfig audioConfig;
        [SerializeField] private AudioCueScheduler scheduler;
        [Tooltip("The player; enemies measure side, pan and distance from this transform.")]
        [SerializeField] private Transform player;

        [Tooltip("Extra t_audio_offset (ms), added to the one the player calibrated (Settings, GDD 3.4), both subtracted from press " +
                 "times. A debug nudge: leave 0.")]
        [SerializeField, Range(-200f, 300f)] private float audioOffsetMs;

        private IGameClock _clock;
        private CombatResolver _resolver;
        private AttackTokenScheduler _turns;
        private readonly List<IStrikeTarget> _targets = new List<IStrikeTarget>();

        /// <summary>Raised for every judgement (Perfect, Partial, Hit, Whiff, Miss). Telemetry hook (tech doc §4).</summary>
        public event Action<JudgementRecord> Judged;

        /// <summary>A press answered an attack, before its reach check (see <see cref="CombatResolver.Answered"/>).</summary>
        public event Action<JudgementRecord> Answered;

        /// <summary>An enemy's Stagger started (GDD 3.5: the Stagger sound, panned to the enemy).</summary>
        public event Action<IStrikeTarget> EnemyStaggered;

        /// <summary>A Strike reached an enemy (also raised for 0 damage when it guarded).</summary>
        public event Action<IStrikeTarget, StrikeOutcome> EnemyStruck;

        /// <summary>
        /// A player Strike reached an enemy (raised with <see cref="EnemyStruck"/>, but not for other damage such as the
        /// reflected darts). The placeholder hit / guarded sounds listen here (DEV-07 S7).
        /// </summary>
        public event Action<IStrikeTarget, StrikeOutcome> StrikeLanded;

        /// <summary>An enemy reached 0 health and left the fight.</summary>
        public event Action<IStrikeTarget> EnemyDied;

        /// <summary>A debug line for the sandbox readout (e.g. the predicted Dodge distance, DEV-07 U2).</summary>
        public event Action<string> Noted;

        /// <summary>
        /// Shows <paramref name="line"/> on the sandbox readout (which also logs it); logs it to the console when no
        /// readout listens.
        /// </summary>
        public void Note(string line)
        {
            if (Noted != null) Noted(line);
            else Debug.Log(line, this);
        }

        private readonly List<Func<bool>> _invulnerabilitySources = new List<Func<bool>>();

        /// <summary>
        /// An enemy attack connected and the player was not invulnerable (DEV-08, GDD 2.6): the one place player health
        /// and the hit-taken sound listen to. Raised right after <see cref="Judged"/> for the Hit; the int is the
        /// attack's damage (<see cref="AttackSpec.Damage"/>).
        /// </summary>
        public event Action<JudgementRecord, int> PlayerHit;

        /// <summary>
        /// An enemy attack connected while the player was invulnerable (Counter, respawn, dying, returning to
        /// SafeGround): still a Hit for telemetry (<see cref="Judged"/>), but no damage and no hit sound.
        /// </summary>
        public event Action<JudgementRecord> PlayerHitAbsorbed;

        /// <summary>
        /// Adds a source of player invulnerability (DEV-08: the Counter's i-frames, the respawn and SafeGround
        /// i-frames). The player is invulnerable while any source returns true. Roll i-frames are not one: a wrong
        /// Dodge is still a Hit (GDD 2.3).
        /// </summary>
        public void AddInvulnerability(Func<bool> source)
        {
            if (source != null && !_invulnerabilitySources.Contains(source)) _invulnerabilitySources.Add(source);
        }

        /// <summary>Removes a source added with <see cref="AddInvulnerability"/>.</summary>
        public void RemoveInvulnerability(Func<bool> source) => _invulnerabilitySources.Remove(source);

        /// <summary>True while any invulnerability source says so.</summary>
        public bool IsPlayerInvulnerable
        {
            get
            {
                for (int i = 0; i < _invulnerabilitySources.Count; i++)
                    if (_invulnerabilitySources[i]()) return true;
                return false;
            }
        }

        /// <summary>
        /// Every enemy must drop the attacks it has coming (the player died, DEV-08 spec D): scheduled tells not started
        /// yet, attacks registered with the resolver. Raised by <see cref="CancelEnemyAttacks"/>; nothing is judged.
        /// </summary>
        public event Action EnemyAttacksCancelled;

        private readonly List<Func<bool>> _comboHolds = new List<Func<bool>>();

        /// <summary>
        /// An enemy's Tell 1 started sounding (DEV-06 spec D; GDD 5.2: the Elder's CALL comes right after Tell 1, before
        /// Tell 2). Raised by the enemy in the first frame at or after the cue's dsp start time (at most one frame late),
        /// never for a Tell 1 cancelled before it sounded.
        /// </summary>
        public event Action<Tell1Info> Tell1Started;

        /// <summary>Called by an enemy when one of its Tell 1 cues starts sounding.</summary>
        public void ReportTell1(in Tell1Info info) => Tell1Started?.Invoke(info);

        /// <summary>
        /// The glint moment of an enemy attack came (DEV-27: T − 0.25 s, the same for every attack; "the eye says when, the ear
        /// says what"). Raised by the enemy in the first frame at or after that time (at most one frame late), for every attack
        /// still live then; never for one cancelled before it (a Perfect cutting a combo, a death, a room reset). An attack
        /// cancelled after it keeps the glint already shown. Not tied to the Tell 2 sound, whose offset differs per attack.
        /// </summary>
        public event Action<AttackGlintInfo> AttackGlintDue;

        /// <summary>Called by an enemy when the glint moment of one of its attacks comes.</summary>
        public void ReportAttackGlint(in AttackGlintInfo info) => AttackGlintDue?.Invoke(info);

        /// <summary>
        /// Adds a source that holds new combos while it returns true (DEV-06: the Elder's TEACH lines play before the enemy
        /// attacks; released when the sequence ends, a time nobody knows in advance). Unlike <see cref="HoldNewCombosUntil"/>
        /// it can be released.
        /// </summary>
        public void AddComboHold(Func<bool> source)
        {
            if (source != null && !_comboHolds.Contains(source)) _comboHolds.Add(source);
        }

        /// <summary>Removes a source added with <see cref="AddComboHold"/>.</summary>
        public void RemoveComboHold(Func<bool> source) => _comboHolds.Remove(source);

        /// <summary>True while any hold added with <see cref="AddComboHold"/> says so.</summary>
        public bool IsComboHeld
        {
            get
            {
                for (int i = 0; i < _comboHolds.Count; i++)
                    if (_comboHolds[i]()) return true;
                return false;
            }
        }

        /// <summary>No enemy may play a new Tell 1 before this time (negative infinity when not held).</summary>
        public double CombosHeldUntil { get; private set; } = double.NegativeInfinity;

        /// <summary>
        /// The player died (DEV-08 spec D): every enemy cancels its pending attacks and gives its turn back, then the
        /// resolver forgets whatever is left (and the anti-mash history). Enemies keep their health and state.
        /// </summary>
        public void CancelEnemyAttacks()
        {
            EnemyAttacksCancelled?.Invoke();
            _resolver?.Clear();
        }

        /// <summary>
        /// No enemy starts a new combo whose Tell 1 would come before <paramref name="tell1NotBefore"/> (DEV-08: the
        /// 1.5 s after a respawn). Later calls only push it later.
        /// </summary>
        public void HoldNewCombosUntil(double tell1NotBefore) =>
            CombosHeldUntil = Math.Max(CombosHeldUntil, tell1NotBefore);

        /// <summary>
        /// True when an enemy may plan a combo at <paramref name="now"/>: no hold from <see cref="AddComboHold"/>, and its
        /// Tell 1 can be no sooner than <paramref name="scheduleAhead"/> from now, so it may plan once that is at or after
        /// <see cref="CombosHeldUntil"/>.
        /// </summary>
        public bool MayPlanCombo(double now, double scheduleAhead) =>
            !IsComboHeld && now + scheduleAhead >= CombosHeldUntil - 1e-9;

        /// <summary>Enemies the player's Strike can reach, in registration order.</summary>
        public IReadOnlyList<IStrikeTarget> Targets => _targets;

        /// <summary>Adds an enemy to the fight (called by the enemy when enabled).</summary>
        public void Register(IStrikeTarget target)
        {
            if (target != null && !_targets.Contains(target)) _targets.Add(target);
        }

        /// <summary>Removes an enemy from the fight (disabled or dead).</summary>
        public void Unregister(IStrikeTarget target) => _targets.Remove(target);

        /// <summary>Called by an enemy when its Stagger starts.</summary>
        public void ReportStagger(IStrikeTarget target) => EnemyStaggered?.Invoke(target);

        /// <summary>
        /// Called by an enemy after it took a hit. <paramref name="byStrike"/>: the player's Strike (false for damage
        /// that is not a Strike, e.g. the reflected darts).
        /// </summary>
        public void ReportStruck(IStrikeTarget target, StrikeOutcome outcome, bool byStrike = true)
        {
            EnemyStruck?.Invoke(target, outcome);
            if (byStrike) StrikeLanded?.Invoke(target, outcome);
        }

        /// <summary>Called by an enemy when it dies.</summary>
        public void ReportDeath(IStrikeTarget target) => EnemyDied?.Invoke(target);

        /// <summary>
        /// Attack turns between enemies (GDD 5.6), or null when the config switches them off. Valid after Awake.
        /// </summary>
        public AttackTokenScheduler AttackTurns =>
            judgementConfig == null || judgementConfig.AttackTurns ? _turns : null;

        /// <summary>The resolver. Valid after Awake.</summary>
        public CombatResolver Resolver => _resolver;
        /// <summary>The shared game clock. Valid after Awake.</summary>
        public IGameClock Clock => _clock;
        /// <summary>The scheduler for enemy cues.</summary>
        public AudioCueScheduler Scheduler => scheduler;
        /// <summary>Combat audio tuning.</summary>
        public CombatAudioConfig AudioConfig => audioConfig;
        /// <summary>The player transform.</summary>
        public Transform Player => player;

        /// <summary>
        /// Replaces the clock and resolver (tests or a Bootstrap-provided clock). Call before Start.
        /// </summary>
        public void Initialize(IGameClock gameClock)
        {
            if (_resolver != null)
            {
                _resolver.Judged -= Relay;
                _resolver.Answered -= RelayAnswered;
            }
            _clock = gameClock ?? throw new ArgumentNullException(nameof(gameClock));
            JudgementWindows windows = judgementConfig != null ? judgementConfig.Windows : JudgementWindows.GddDefault;
            float grace = judgementConfig != null ? judgementConfig.UnansweredGraceSeconds : 0.05f;
            float lockout = judgementConfig != null ? judgementConfig.EarlyPressLockoutSeconds : 0.2f;
            _resolver = new CombatResolver(_clock, windows, grace, lockout) { AudioOffsetSeconds = CurrentOffsetSeconds };
            _resolver.Judged += Relay;
            _resolver.Answered += RelayAnswered;
            _turns = judgementConfig != null
                ? new AttackTokenScheduler(judgementConfig.AttackTurnGapSeconds, judgementConfig.AttackTurnJitterSeconds,
                    judgementConfig.AttackTurnSeed)
                : new AttackTokenScheduler();
            if (scheduler != null) scheduler.SetClock(_clock);
        }

        private double CurrentOffsetSeconds => audioOffsetMs / 1000.0 + GameSettings.Shared.AudioOffsetSeconds;

        private void Awake()
        {
            if (judgementConfig == null) Debug.LogWarning("[CombatDirector] no CombatJudgementConfig; using GDD defaults.", this);
            if (scheduler == null) Debug.LogError("[CombatDirector] no AudioCueScheduler assigned; tells cannot play.", this);
            if (player == null) Debug.LogError("[CombatDirector] no player transform assigned.", this);
            if (_resolver != null) return;
            if (clock == null && !TryGetComponent(out clock)) clock = gameObject.AddComponent<DspGameClock>();
            Initialize(clock);
        }

        private void Update()
        {
            // Live tuning from the inspector / config asset.
            if (judgementConfig != null)
            {
                _resolver.Windows = judgementConfig.Windows;
                _resolver.UnansweredGraceSeconds = judgementConfig.UnansweredGraceSeconds;
                _resolver.EarlyPressLockoutSeconds = judgementConfig.EarlyPressLockoutSeconds;
                _turns.MinGapSeconds = judgementConfig.AttackTurnGapSeconds;
                _turns.MaxJitterSeconds = judgementConfig.AttackTurnJitterSeconds;
            }
            _resolver.AudioOffsetSeconds = CurrentOffsetSeconds; // also when changed mid-game (Settings, calibration)
            _resolver.Tick();
        }

        private void OnDestroy()
        {
            if (_resolver == null) return;
            _resolver.Judged -= Relay;
            _resolver.Answered -= RelayAnswered;
        }

        private void Relay(JudgementRecord record)
        {
            Judged?.Invoke(record);
            if (record.Result != CombatResult.Hit || record.Attack == null) return;
            if (IsPlayerInvulnerable) PlayerHitAbsorbed?.Invoke(record);
            else PlayerHit?.Invoke(record, record.Attack.Spec.Damage);
        }
        private void RelayAnswered(JudgementRecord record) => Answered?.Invoke(record);
    }
}
