using UnityEngine;

namespace Sightless.Enemies
{
    /// <summary>
    /// Tuning shared by every patrolling enemy (DEV-25; GDD v2.2 5.6): speeds, pauses, detect and lose ranges, spacing, and
    /// how the ground is probed. Asset: Assets/_Project/Data/Enemies/EnemyAiConfig.asset. Read live by the <c>EnemyAi</c> component.
    /// </summary>
    [CreateAssetMenu(menuName = "Sightless/Enemies/Enemy AI Config", fileName = "EnemyAiConfig")]
    public sealed class EnemyAiConfig : ScriptableObject
    {
        [Header("Patrol")]
        [Tooltip("Walking speed on patrol and on the way back (u/s). DEV-25: 1.5.")]
        [SerializeField, Min(0.1f)] private float patrolSpeed = 1.5f;
        [Tooltip("Pause at each end of the patrol, and when an edge or a wall turns it round (s). DEV-25: 0.6.")]
        [SerializeField, Min(0f)] private float patrolPauseSeconds = 0.6f;

        [Header("Chase")]
        [Tooltip("Speed toward the player (u/s). DEV-25: 3.5.")]
        [SerializeField, Min(0.1f)] private float chaseSpeed = 3.5f;
        [Tooltip("Stops this far inside the attack's reach (reach + both half bodies), so a small step of the player keeps " +
                 "it in reach (u). DEV-25 Q9: 0.3.")]
        [SerializeField, Min(0f)] private float approachMargin = 0.3f;
        [Tooltip("Never walks closer than this to another enemy on its floor, along x (u). DEV-25: 1.")]
        [SerializeField, Min(0f)] private float minSpacing = 1f;

        [Header("Sight")]
        [Tooltip("Sees the player within this horizontal distance, same floor, no wall between, behind it too (u). DEV-25: 8.")]
        [SerializeField, Min(0f)] private float detectRange = 8f;
        [Tooltip("Gives up the chase beyond this horizontal distance (u). DEV-25: 14.")]
        [SerializeField, Min(0f)] private float loseRange = 14f;
        [Tooltip("Same floor: the player's feet the last time it stood on ground are within this of the enemy's feet (u). " +
                 "DEV-25 Q1: 1.0.")]
        [SerializeField, Min(0f)] private float sameFloorTolerance = 1f;
        [Tooltip("Gives up after not seeing the player (another floor, or behind a wall) this long in a row (s). DEV-25 Q2: 3.")]
        [SerializeField, Min(0f)] private float loseSightSeconds = 3f;

        [Header("Attack")]
        [Tooltip("Stands still this long after the T of the last hit planned (its Recovery), on the game clock (s). " +
                 "DEV-25 Q4: 0.5.")]
        [SerializeField, Min(0f)] private float attackRecoverySeconds = 0.5f;

        [Header("Ground probes")]
        [Tooltip("Layers the ground, walls and one-way platforms are on. Moving bodies (a Rigidbody2D that is not Static: " +
                 "the player) and triggers are always ignored.")]
        [SerializeField] private LayerMask groundMask = ~0;
        [Tooltip("How far below the feet the leading foot looks for ground (u).")]
        [SerializeField, Min(0.01f)] private float edgeProbeDepth = 0.3f;
        [Tooltip("The leading foot is this far inside the body's half width (u).")]
        [SerializeField, Min(0f)] private float edgeProbeInset = 0.05f;
        [Tooltip("Height above the feet of the low wall probe (u); the high one and the sight ray are at half the body.")]
        [SerializeField, Min(0.05f)] private float lowWallProbeHeight = 0.3f;

        /// <summary>The model's tuning.</summary>
        public EnemyAiSettings Settings => new EnemyAiSettings
        {
            PatrolSpeed = patrolSpeed,
            PatrolPauseSeconds = patrolPauseSeconds,
            ChaseSpeed = chaseSpeed,
            DetectRange = detectRange,
            LoseRange = loseRange,
            SameFloorTolerance = sameFloorTolerance,
            LoseSightSeconds = loseSightSeconds,
            MinSpacing = minSpacing,
            ApproachMargin = approachMargin,
        };

        /// <summary>Recovery after the last hit (s).</summary>
        public float AttackRecoverySeconds => attackRecoverySeconds;
        /// <summary>Ground layers.</summary>
        public LayerMask GroundMask => groundMask;
        /// <summary>Edge probe depth (u).</summary>
        public float EdgeProbeDepth => edgeProbeDepth;
        /// <summary>Edge probe inset (u).</summary>
        public float EdgeProbeInset => edgeProbeInset;
        /// <summary>Low wall probe height (u).</summary>
        public float LowWallProbeHeight => lowWallProbeHeight;
        /// <summary>Detect range (u), for the gizmos.</summary>
        public float DetectRange => detectRange;
        /// <summary>Lose range (u), for the gizmos.</summary>
        public float LoseRange => loseRange;
    }
}
