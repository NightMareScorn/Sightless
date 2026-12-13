using UnityEngine;

namespace Sightless.Enemies
{
    /// <summary>
    /// What the eye is shown about every ordinary enemy, shared by all of them (DEV-26, DEV-27; GDD v2.2 4.1): the body
    /// flushes red for a moment when it takes damage (instead of a Hurt clip that would hide its wind-up).
    /// Asset: Assets/_Project/Data/Enemies/EnemyFeedbackConfig.asset.
    /// </summary>
    [CreateAssetMenu(menuName = "Sightless/Enemies/Enemy Feedback Config", fileName = "EnemyFeedbackConfig")]
    public sealed class EnemyFeedbackConfig : ScriptableObject
    {
        /// <summary>Default red tint (DEV-26 E): multiplied onto a sprite, shown as is on a placeholder block.</summary>
        public static readonly Color DefaultHurtFlashTint = new Color(1f, 0.45f, 0.45f, 1f);
        /// <summary>Default red flush length (s).</summary>
        public const float DEFAULT_HURT_FLASH_SECONDS = 0.1f;

        [Header("Damage flush (DEV-26 E)")]
        [Tooltip("Colour of the flush when the enemy takes damage and lives: multiplied onto the sprite's colour; a " +
                 "placeholder block (tinted by phase) shows it as is. Must read clearly apart from the white Tell glint.")]
        [SerializeField] private Color hurtFlashTint = DefaultHurtFlashTint;
        [Tooltip("How long the flush lasts after each damaging hit (s, game clock). DEV-26: 0.1.")]
        [SerializeField, Range(0.02f, 0.5f)] private float hurtFlashSeconds = DEFAULT_HURT_FLASH_SECONDS;

        /// <summary>Red flush colour.</summary>
        public Color HurtFlashTint => hurtFlashTint;
        /// <summary>Red flush length (s).</summary>
        public float HurtFlashSeconds => hurtFlashSeconds;
    }
}
