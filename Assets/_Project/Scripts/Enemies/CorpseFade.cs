using UnityEngine;

namespace Sightless.Enemies
{
    /// <summary>
    /// The body an enemy leaves (ART-05): once the Death clip has played it fades its alpha to 0 over
    /// <see cref="FadeSeconds"/>, then switches itself off. Visual only. The enemy's reset / respawn still hides it at once
    /// (<see cref="EnemyAnimationDriver"/> turns the GameObject off), and the next death starts over at full alpha.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class CorpseFade : MonoBehaviour
    {
        [Tooltip("Death clip length (s): the body holds full alpha this long, then fades.")]
        [SerializeField, Min(0f)] private float holdSeconds = 0.5f;
        [Tooltip("Fade from full alpha to 0 (s), then the body is switched off.")]
        [SerializeField, Min(0f)] private float fadeSeconds = 2f;

        private SpriteRenderer _sprite;
        private float _startedAt;

        /// <summary>Seconds at full alpha before the fade (the Death clip).</summary>
        public float HoldSeconds => holdSeconds;
        /// <summary>Seconds of the fade.</summary>
        public float FadeSeconds => fadeSeconds;

        /// <summary>Sets the hold (Death clip length) and fade times; the builder calls it.</summary>
        public void Configure(float hold, float fade)
        {
            holdSeconds = Mathf.Max(0f, hold);
            fadeSeconds = Mathf.Max(0f, fade);
        }

        /// <summary>
        /// Alpha <paramref name="elapsed"/> s after death: 1 through the hold, then linear to 0 over the fade (0 from
        /// hold + fade on; a zero fade drops straight to 0 at the end of the hold).
        /// </summary>
        public static float AlphaAt(float elapsed, float hold, float fade)
        {
            if (elapsed < hold) return 1f;
            if (fade <= 0f) return 0f;
            return Mathf.Clamp01(1f - (elapsed - hold) / fade);
        }

        /// <summary>Starts the hold and fade at <paramref name="now"/> (s), at full alpha.</summary>
        public void Begin(float now)
        {
            _startedAt = now;
            Apply(1f);
        }

        /// <summary>Advances to <paramref name="now"/>: sets the alpha and switches the body off once it reaches 0.</summary>
        public void Step(float now)
        {
            float elapsed = now - _startedAt;
            Apply(AlphaAt(elapsed, holdSeconds, fadeSeconds));
            if (elapsed >= holdSeconds + fadeSeconds) gameObject.SetActive(false);
        }

        private void OnEnable() => Begin(Time.time);

        private void Update() => Step(Time.time);

        private void Apply(float alpha)
        {
            if (_sprite == null) _sprite = GetComponent<SpriteRenderer>();
            Color c = _sprite.color;
            c.a = alpha;
            _sprite.color = c;
        }
    }
}
