using System;
using System.Collections.Generic;
using Sightless.Audio;
using Sightless.Core.Timing;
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

        [Tooltip("t_audio_offset (ms) of GDD 3.4, subtracted from press times. Temporary home until AudioCalibration " +
                 "(later task) measures it. Leave 0 if InputReader already applies it.")]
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

        /// <summary>
        /// Asked when an attack connects: true while the player cannot be hurt by a Strike move (the Counter's
        /// i-frames, plan Q7). The judgement is still a Hit for telemetry; enemies just do not raise PlayerHit.
        /// Roll i-frames are not included: a wrong Dodge is still a Hit (GDD 2.3).
        /// </summary>
        public Func<bool> PlayerInvulnerable { get; set; }

        /// <summary>True while <see cref="PlayerInvulnerable"/> says so.</summary>
        public bool IsPlayerInvulnerable => PlayerInvulnerable != null && PlayerInvulnerable();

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
            _resolver = new CombatResolver(_clock, windows, grace, lockout) { AudioOffsetSeconds = audioOffsetMs / 1000.0 };
            _resolver.Judged += Relay;
            _resolver.Answered += RelayAnswered;
            _turns = judgementConfig != null
                ? new AttackTokenScheduler(judgementConfig.AttackTurnGapSeconds, judgementConfig.AttackTurnJitterSeconds,
                    judgementConfig.AttackTurnSeed)
                : new AttackTokenScheduler();
            if (scheduler != null) scheduler.SetClock(_clock);
        }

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
            _resolver.AudioOffsetSeconds = audioOffsetMs / 1000.0;
            _resolver.Tick();
        }

        private void OnDestroy()
        {
            if (_resolver == null) return;
            _resolver.Judged -= Relay;
            _resolver.Answered -= RelayAnswered;
        }

        private void Relay(JudgementRecord record) => Judged?.Invoke(record);
        private void RelayAnswered(JudgementRecord record) => Answered?.Invoke(record);
    }
}
