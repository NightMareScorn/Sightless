using UnityEngine;

namespace Sightless.Player
{
    /// <summary>
    /// Health, Tea, death and hazard tuning of the Disciple (GDD 2.6, 2.7, 2.9; DEV-08, rules decided 09/12/2026).
    /// Asset: Assets/_Project/Data/Config/PlayerHealthConfig.asset. Re-read every frame, so it can be tuned in Play mode.
    /// </summary>
    [CreateAssetMenu(menuName = "Sightless/Player/Health Config", fileName = "PlayerHealthConfig")]
    public sealed class PlayerHealthConfig : ScriptableObject
    {
        [Header("Health (GDD 2.6)")]
        [SerializeField, Min(1)] private int maxHealth = 100;
        [Tooltip("Damage of a pit or spikes. GDD 2.6: 20. Enemy damage comes from each AttackDefinition.")]
        [SerializeField, Min(0)] private int hazardDamage = 20;
        [Tooltip("Low health, as a fraction of max: the heartbeat plays and the bar turns Danger (GDD 2.6, art bible §7). 0.2.")]
        [SerializeField, Range(0f, 1f)] private float lowHealthFraction = 0.2f;

        [Header("Tea (GDD 2.6, 2.9; decided 09/12)")]
        [SerializeField, Min(0)] private int teaCharges = 2;
        [SerializeField] private TeaSettings tea = TeaSettings.Default;

        [Header("Death and respawn (GDD 2.7; decided 09/12)")]
        [Tooltip("Controls locked, no hits, death sound; then respawn (s).")]
        [SerializeField, Min(0f)] private float deathSeconds = 1.0f;
        [Tooltip("Invulnerable for this long after a respawn (s).")]
        [SerializeField, Min(0f)] private float respawnInvulnerableSeconds = 3.0f;
        [Tooltip("No enemy plays a new Tell 1 until this long after the respawn (s): the Disciple appears and draws.")]
        [SerializeField, Min(0f)] private float enemyHoldSeconds = 1.5f;

        [Header("Dream loop (GDD 2.7; DEV-14, decided 14/12)")]
        [Tooltip("No Tea left in a scene with a dream loop: after the death time the screen darkens for this long (s).")]
        [SerializeField, Min(0f)] private float dreamFadeOutSeconds = 0.6f;
        [Tooltip("Fully black; the area is reset and the Disciple moved to the Ash Shrine at its start (s).")]
        [SerializeField, Min(0f)] private float dreamBlackSeconds = 0.3f;
        [Tooltip("The screen lightens on the Ash Shrine (s). The respawn invulnerability and enemy hold start after it.")]
        [SerializeField, Min(0f)] private float dreamFadeInSeconds = 0.6f;

        [Header("Pits and spikes (GDD 2.6, 2.7)")]
        [Tooltip("Frozen and hidden before the move to SafeGround (s).")]
        [SerializeField, Min(0f)] private float hazardReturnSeconds = 0.5f;
        [Tooltip("Invulnerable for this long after the move to SafeGround (s).")]
        [SerializeField, Min(0f)] private float hazardInvulnerableSeconds = 1.0f;
        [Tooltip("Invulnerability (respawn, SafeGround, Counter) protects from spikes: no damage, no return. A pit while " +
                 "invulnerable always takes no damage and still brings the player back to SafeGround.")]
        [SerializeField] private bool invulnerabilityBlocksSpikes = true;

        /// <summary>Maximum health.</summary>
        public int MaxHealth => maxHealth;
        /// <summary>Damage of a pit or spikes.</summary>
        public int HazardDamage => hazardDamage;
        /// <summary>Low-health threshold as a fraction of max.</summary>
        public float LowHealthFraction => lowHealthFraction;
        /// <summary>Tea charges when full.</summary>
        public int TeaCharges => teaCharges;
        /// <summary>Tea tuning.</summary>
        public TeaSettings Tea => tea;
        /// <summary>Death time (s).</summary>
        public float DeathSeconds => deathSeconds;
        /// <summary>Invulnerability after a respawn (s).</summary>
        public float RespawnInvulnerableSeconds => respawnInvulnerableSeconds;
        /// <summary>Enemies start no combo this long after a respawn (s).</summary>
        public float EnemyHoldSeconds => enemyHoldSeconds;
        /// <summary>Hazard return time (s).</summary>
        public float HazardReturnSeconds => hazardReturnSeconds;
        /// <summary>Invulnerability after a hazard return (s).</summary>
        public float HazardInvulnerableSeconds => hazardInvulnerableSeconds;
        /// <summary>Invulnerability protects from spikes.</summary>
        public bool InvulnerabilityBlocksSpikes => invulnerabilityBlocksSpikes;

        /// <summary>The timing part, for <see cref="PlayerLifeModel"/>.</summary>
        public LifeTimings Timings => new LifeTimings
        {
            DeathSeconds = deathSeconds,
            RespawnInvulnerableSeconds = respawnInvulnerableSeconds,
            EnemyHoldSeconds = enemyHoldSeconds,
            HazardReturnSeconds = hazardReturnSeconds,
            HazardInvulnerableSeconds = hazardInvulnerableSeconds,
            TeaLockSeconds = tea.LockSeconds,
            DreamFadeOutSeconds = dreamFadeOutSeconds,
            DreamBlackSeconds = dreamBlackSeconds,
            DreamFadeInSeconds = dreamFadeInSeconds,
        };
    }
}
