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
        /// <summary>Default glint length (s).</summary>
        public const float DEFAULT_GLINT_SECONDS = 0.2f;
        /// <summary>Default glint height above the head top (u).</summary>
        public const float DEFAULT_GLINT_HEIGHT = 0.3f;
        /// <summary>Default size at the end of the glint (factor).</summary>
        public const float DEFAULT_GLINT_END_SCALE = 0.5f;
        /// <summary>Default sorting order of the glint above the body.</summary>
        public const int DEFAULT_GLINT_SORTING_OFFSET = 6;
        /// <summary>The palette's white (#F4F2FA, Art/palette.png).</summary>
        public static readonly Color DefaultGlintColor = new Color32(0xf4, 0xf2, 0xfa, 0xff);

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

        [Tooltip("The glint picture (placeholder: Art/VFX/Combat/vfx_tell_glint.png, a 9 x 9 px four-point star). The same for " +
                 "every attack and enemy.")]
        [SerializeField] private Sprite glintSprite;
        [Tooltip("Glint colour: the palette's white. No colour per attack (the eye must not tell what the ear tells).")]
        [SerializeField] private Color glintColor = DefaultGlintColor;
        [Tooltip("How long one glint lasts (s). DEV-27: 0.2.")]
        [SerializeField, Range(0.05f, 0.5f)] private float glintSeconds = DEFAULT_GLINT_SECONDS;
        [Tooltip("Height of the glint's centre above the top of the head (u; EnemyTellGlint.HeadHeight). DEV-27: 0.3.")]
        [SerializeField, Range(0f, 2f)] private float glintHeight = DEFAULT_GLINT_HEIGHT;
        [Tooltip("Size at the end of the glint, as a factor of the start (it shrinks and fades). DEV-27 Q4: 0.5.")]
        [SerializeField, Range(0f, 1f)] private float glintEndScale = DEFAULT_GLINT_END_SCALE;
        [Tooltip("Sorting order of the glint above the enemy's body (body 5 → glint 11, above the spear and darts).")]
        [SerializeField, Range(1, 20)] private int glintSortingOffset = DEFAULT_GLINT_SORTING_OFFSET;

        /// <summary>Glint lead before T (s).</summary>
        public float GlintLeadSeconds => glintLeadSeconds;
        /// <summary>Glint picture.</summary>
        public Sprite GlintSprite => glintSprite;
        /// <summary>Glint colour.</summary>
        public Color GlintColor => glintColor;
        /// <summary>Glint length (s).</summary>
        public float GlintSeconds => glintSeconds;
        /// <summary>Glint height above the head top (u).</summary>
        public float GlintHeight => glintHeight;
        /// <summary>Size at the end of the glint.</summary>
        public float GlintEndScale => glintEndScale;
        /// <summary>Glint sorting order above the body.</summary>
        public int GlintSortingOffset => glintSortingOffset;

        /// <summary>Red flush colour.</summary>
        public Color HurtFlashTint => hurtFlashTint;
        /// <summary>Red flush length (s).</summary>
        public float HurtFlashSeconds => hurtFlashSeconds;
    }
}
