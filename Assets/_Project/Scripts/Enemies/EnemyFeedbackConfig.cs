using UnityEngine;

namespace Sightless.Enemies
{
    /// <summary>
    /// What the eye is shown about every ordinary enemy, shared by all of them (DEV-26, DEV-27; GDD v2.2 4.1): the body
    /// flushes red for a moment when it takes damage (instead of a Hurt clip that would hide its wind-up); a white glint above
    /// it says "now" a fixed time before each attack lands, the same for every attack ("the eye says when, the ear says what").
    /// Asset: Assets/_Project/Data/Enemies/EnemyFeedbackConfig.asset.
    /// </summary>
    [CreateAssetMenu(menuName = "Sightless/Enemies/Enemy Feedback Config", fileName = "EnemyFeedbackConfig")]
    public sealed class EnemyFeedbackConfig : ScriptableObject
    {
        /// <summary>Default red tint (DEV-26 E): multiplied onto a sprite, shown as is on a placeholder block.</summary>
        public static readonly Color DefaultHurtFlashTint = new Color(1f, 0.45f, 0.45f, 1f);
        /// <summary>Default red flush length (s).</summary>
        public const float DEFAULT_HURT_FLASH_SECONDS = 0.1f;
        /// <summary>Default glint lead before T (s), GDD 3.1.</summary>
        public const float DEFAULT_GLINT_LEAD_SECONDS = 0.25f;

        [Header("Damage flush (DEV-26 E)")]
        [Tooltip("Colour of the flush when the enemy takes damage and lives: multiplied onto the sprite's colour; a " +
                 "placeholder block (tinted by phase) shows it as is. Must read clearly apart from the white Tell glint.")]
        [SerializeField] private Color hurtFlashTint = DefaultHurtFlashTint;
        [Tooltip("How long the flush lasts after each damaging hit (s, game clock). DEV-26: 0.1.")]
        [SerializeField, Range(0.02f, 0.5f)] private float hurtFlashSeconds = DEFAULT_HURT_FLASH_SECONDS;

        [Header("Tell glint (DEV-27)")]
        [Tooltip("The glint shows this long before T, for every attack and every enemy (s). GDD 3.1: 0.25. Not the Tell 2 " +
                 "sound offset (Spear 0.15, Darts 0.112): the eye needs ~0.2 s to react. Keep it below every attack's lead time.")]
        [SerializeField, Range(0.05f, 0.6f)] private float glintLeadSeconds = DEFAULT_GLINT_LEAD_SECONDS;

        /// <summary>Glint lead before T (s).</summary>
        public float GlintLeadSeconds => glintLeadSeconds;

        /// <summary>Red flush colour.</summary>
        public Color HurtFlashTint => hurtFlashTint;
        /// <summary>Red flush length (s).</summary>
        public float HurtFlashSeconds => hurtFlashSeconds;
    }
}
