using UnityEngine;

namespace Sightless.Core
{
    /// <summary>
    /// Plays a strip of sprites on the <see cref="SpriteRenderer"/> beside it at a fixed frame rate, without an Animator
    /// (ART-05 Prologue VFX: fire, embers, darts in flight). Restarts from <see cref="StartFrame"/> each time it is enabled.
    /// A looping strip never ends; a one-shot strip shows each frame once, then turns the renderer off (art bible §8: hide
    /// with <c>SpriteRenderer.enabled</c>, not alpha) until the next enable.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class SpriteFrameLoop : MonoBehaviour
    {
        [Tooltip("Frames in play order (a sliced sheet, _0 to _n).")]
        [SerializeField] private Sprite[] frames;
        [Tooltip("Frames per second (art bible §8: 8 for fire and embers, 12 for fast motion).")]
        [SerializeField, Min(0.01f)] private float fps = 8f;
        [Tooltip("Loop forever; off plays the strip once, then hides the renderer.")]
        [SerializeField] private bool loop = true;
        [Tooltip("Frame shown first, so copies side by side do not flicker in step.")]
        [SerializeField, Min(0)] private int startFrame;

        private SpriteRenderer _renderer;
        private float _elapsed;

        /// <summary>The frames, in play order.</summary>
        public Sprite[] Frames => frames;

        /// <summary>Frames per second.</summary>
        public float Fps => fps;

        /// <summary>True when the strip loops.</summary>
        public bool Loop => loop;

        /// <summary>First frame shown after each enable.</summary>
        public int StartFrame => startFrame;

        /// <summary>Sets every field (editor builders; tests).</summary>
        public void Configure(Sprite[] strip, float framesPerSecond, bool looping, int first)
        {
            frames = strip;
            fps = Mathf.Max(0.01f, framesPerSecond);
            loop = looping;
            startFrame = Mathf.Max(0, first);
        }

        /// <summary>
        /// Index of the frame shown <paramref name="seconds"/> after the start, or -1 once a one-shot strip has played
        /// through (and for an empty strip). The first frame is <paramref name="first"/> modulo <paramref name="count"/>.
        /// </summary>
        public static int FrameAt(float seconds, float framesPerSecond, int count, int first, bool looping)
        {
            if (count <= 0) return -1;
            int step = Mathf.FloorToInt(Mathf.Max(0f, seconds) * Mathf.Max(0.01f, framesPerSecond));
            if (!looping && step >= count) return -1;
            return (first + step) % count;
        }

        private void Awake() => _renderer = GetComponent<SpriteRenderer>();

        private void OnEnable()
        {
            _elapsed = 0f;
            Show(0f);
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            Show(_elapsed);
        }

        private void Show(float seconds)
        {
            if (_renderer == null || frames == null) return;
            int i = FrameAt(seconds, fps, frames.Length, startFrame, loop);
            if (i < 0)
            {
                if (_renderer.enabled) _renderer.enabled = false;
                return;
            }
            if (!_renderer.enabled) _renderer.enabled = true;
            if (_renderer.sprite != frames[i]) _renderer.sprite = frames[i];
        }
    }
}
