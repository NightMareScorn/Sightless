using Sightless.Combat;
using UnityEngine;

namespace Sightless.Enemies
{
    /// <summary>
    /// Draws the Tell glint of one enemy (DEV-27): a white four-point star above its head at the glint moment of each attack
    /// (<see cref="CombatDirector.AttackGlintDue"/>, T − 0.25 s), for 0.2 s, shrinking and fading (<see cref="TellGlintModel"/>).
    /// The same picture, colour, size and length for every attack and every enemy, so the eye only says when; the ear says what.
    /// Placed <see cref="EnemyFeedbackConfig.GlintHeight"/> above the enemy's head (<see cref="HeadHeight"/>: the top of its
    /// first idle frame, measured and stored by PrologueBuilder; the placeholder block uses <see cref="RhythmEnemy.BodyHeight"/>),
    /// fixed for the enemy kind (a raised sword does not move it), centred on it, following it, never flipped; its own
    /// renderer, so neither the red flush nor the debug tint reach it.
    /// Usage: beside the enemy; <c>glint</c> is a child SpriteRenderer drawn above the body (CombatSandboxBuilder makes it).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyTellGlint : MonoBehaviour
    {
        [SerializeField] private RhythmEnemy enemy;
        [SerializeField] private EnemyFeedbackConfig config;
        [Tooltip("The glint renderer (child of the enemy, sorting order above the body). Hidden between glints.")]
        [SerializeField] private SpriteRenderer glint;
        [Tooltip("Top of the head above the feet (u): the highest opaque pixel of the enemy's first idle frame, measured by " +
                 "PrologueBuilder (SpriteMeasure). 0 = the body height (placeholder block in the sandbox). Fixed: animation " +
                 "frames do not move the glint.")]
        [SerializeField, Min(0f)] private float headHeight;

        private TellGlintModel _model;
        private CombatDirector _director;

        /// <summary>The glint model (valid after Awake).</summary>
        public TellGlintModel Model => _model;

        /// <summary>Top of the head above the feet (u) the glint is placed over: the stored head height, else the body height.</summary>
        public float HeadHeight => headHeight > 0f ? headHeight : enemy != null ? enemy.BodyHeight : 0f;

        private float Seconds => config != null ? config.GlintSeconds : EnemyFeedbackConfig.DEFAULT_GLINT_SECONDS;
        private float EndScale => config != null ? config.GlintEndScale : EnemyFeedbackConfig.DEFAULT_GLINT_END_SCALE;
        private float Height => config != null ? config.GlintHeight : EnemyFeedbackConfig.DEFAULT_GLINT_HEIGHT;
        private Color Colour => config != null ? config.GlintColor : EnemyFeedbackConfig.DefaultGlintColor;

        private void Awake() => _model = new TellGlintModel(Seconds, EndScale);

        private void OnEnable()
        {
            _model?.Reset();
            Hide();
            _director = enemy != null ? enemy.Director : null;
            if (_director != null) _director.AttackGlintDue += OnGlintDue;
        }

        private void OnDisable()
        {
            if (_director != null) _director.AttackGlintDue -= OnGlintDue;
            _director = null;
            Hide();
        }

        private void OnGlintDue(AttackGlintInfo info)
        {
            if (ReferenceEquals(info.Source, enemy)) _model.Trigger(info.GlintTime);
        }

        private void LateUpdate()
        {
            if (enemy == null || glint == null) return;
            _model.Seconds = Seconds; // live tuning
            _model.EndScale = EndScale;
            GlintPose pose = _model.Evaluate(enemy.GameTime);
            if (glint.enabled != pose.Visible) glint.enabled = pose.Visible;
            if (!pose.Visible) return;
            Transform t = glint.transform;
            t.position = GlintPosition(enemy.Position, HeadHeight, Height);
            t.localScale = new Vector3(pose.Scale, pose.Scale, 1f);
            Color c = Colour;
            c.a *= pose.Alpha;
            glint.color = c;
            glint.flipX = false;
        }

        /// <summary>Where the glint is centred: above the feet at <paramref name="feet"/>, the head top plus <paramref name="height"/>.</summary>
        public static Vector3 GlintPosition(Vector2 feet, float headHeight, float height) =>
            new Vector3(feet.x, feet.y + headHeight + height, 0f);

        private void Hide()
        {
            if (glint != null && glint.enabled) glint.enabled = false;
        }
    }
}
