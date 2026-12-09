using UnityEngine;

namespace Sightless.Combat
{
    /// <summary>
    /// Global judgement tuning (GDD 2.4). The Perfect window depends on the area (and later DDA),
    /// not on the attack, so it lives here rather than in <see cref="AttackDefinition"/>.
    /// Asset: Assets/_Project/Data/Attacks/CombatJudgementConfig.asset.
    /// </summary>
    [CreateAssetMenu(menuName = "Sightless/Combat/Judgement Config", fileName = "CombatJudgementConfig")]
    public sealed class CombatJudgementConfig : ScriptableObject
    {
        [Tooltip("Timing windows of GDD 2.4 (seconds).")]
        [SerializeField] private JudgementWindows windows = JudgementWindows.GddDefault;

        [Tooltip("Seconds after Δ passes -lateTolerance before an unanswered attack is declared a Hit. " +
                 "Covers input events delivered a frame after their timestamp. Not in the GDD (implementation detail).")]
        [SerializeField, Range(0f, 0.2f)] private float unansweredGraceSeconds = 0.05f;

        [Tooltip("After an early press (Tell 1 heard, window not open yet) that response is locked out for this long (s); " +
                 "presses during it are ignored, the next press after it is judged normally. User decision on DEV-05.")]
        [SerializeField, Range(0f, 1f)] private float earlyPressLockoutSeconds = 0.12f;

        [Header("Attack turns (GDD 5.6, several enemies)")]
        [Tooltip("Only one enemy attacks at a time. Off: every enemy follows its own rhythm (attacks may overlap).")]
        [SerializeField] private bool attackTurns = true;
        [Tooltip("Another enemy's Tell 1 starts at least this long after the T of the last hit of the previous combo (s). GDD 5.6: 0.8.")]
        [SerializeField, Range(0f, 3f)] private float attackTurnGapSeconds = 0.8f;
        [Tooltip("Random extra delay added to that gap, 0..this (s). GDD 5.6: 0.4.")]
        [SerializeField, Range(0f, 2f)] private float attackTurnJitterSeconds = 0.4f;
        [Tooltip("Seed of the turn order and jitter (fixed = the same order every run).")]
        [SerializeField] private int attackTurnSeed = 0;

        /// <summary>True when only one enemy attacks at a time.</summary>
        public bool AttackTurns => attackTurns;
        /// <summary>Gap between two enemies' attacks (s).</summary>
        public float AttackTurnGapSeconds => attackTurnGapSeconds;
        /// <summary>Random extra gap (s).</summary>
        public float AttackTurnJitterSeconds => attackTurnJitterSeconds;
        /// <summary>Seed of the attack turns.</summary>
        public int AttackTurnSeed => attackTurnSeed;

        /// <summary>Timing windows.</summary>
        public JudgementWindows Windows => windows;

        /// <summary>Grace before an unanswered attack resolves as Hit (s).</summary>
        public float UnansweredGraceSeconds => unansweredGraceSeconds;

        /// <summary>Lockout of a response after an early press (s).</summary>
        public float EarlyPressLockoutSeconds => earlyPressLockoutSeconds;
    }
}
