using UnityEngine;

namespace Sightless.CameraRig
{
    /// <summary>
    /// Camera shake and bump, pure logic, after deepnight's gameBase <c>Camera.hx</c>:
    /// <list type="bullet">
    /// <item><b>Shake</b>: x follows a cosine and y a sine of different frequencies, scaled by the
    /// amplitude and by the time left (linear decay), so the motion is smooth and never repeats
    /// the same path on both axes.</item>
    /// <item><b>Bump</b>: an abrupt offset in one direction that decays by a fixed share per frame.</item>
    /// </list>
    /// Project rules on top (GDD 2.10): amplitudes are whole pixels, a new shake replaces the
    /// running one, the total offset is capped per axis, and a 0..1 intensity setting scales it.
    /// Only the world camera uses the result; HUD in screen space never moves.
    /// </summary>
    public sealed class CameraShakeModel
    {
        /// <summary>Radians per 60 Hz frame of the horizontal oscillation (reference value).</summary>
        public const float FREQUENCY_X = 1.1f;
        /// <summary>Radians per 60 Hz frame of the vertical oscillation (reference value).</summary>
        public const float FREQUENCY_Y = 1.7f;
        /// <summary>Phase of the vertical oscillation (reference value).</summary>
        public const float PHASE_Y = 0.3f;

        private const float REFERENCE_FPS = 60f;

        private ShakePreset _preset;
        private float _elapsed;
        private float _frames;
        private Vector2 _bump;
        private float _intensity = 1f;

        /// <summary>Per-axis cap of shake + bump, pixels.</summary>
        public int MaxPixels { get; set; } = 3;

        /// <summary>Share of a bump kept per 60 Hz frame (reference: 0.85).</summary>
        public float BumpFriction { get; set; } = 0.85f;

        /// <summary>Settings "Screen shake": 0, 0.5 or 1 (any 0..1 works).</summary>
        public float Intensity
        {
            get => _intensity;
            set => _intensity = Mathf.Clamp01(value);
        }

        /// <summary>True while a shake is running.</summary>
        public bool IsShaking => _preset.DurationSeconds > 0f && _elapsed < _preset.DurationSeconds;

        /// <summary>Current shake amplitude after the linear decay, pixels (before intensity and cap).</summary>
        public float ShakeAmplitudePixels =>
            IsShaking ? _preset.AmplitudePixels * (1f - _elapsed / _preset.DurationSeconds) : 0f;

        /// <summary>Remaining bump, pixels (before intensity and cap).</summary>
        public Vector2 BumpOffset => _bump;

        /// <summary>Starts <paramref name="preset"/>, replacing any running shake.</summary>
        public void Shake(ShakePreset preset)
        {
            _preset = preset;
            _elapsed = 0f;
            _frames = 0f;
        }

        /// <summary>Adds an abrupt offset of <paramref name="pixels"/> (x right, y up) that then decays.</summary>
        public void Bump(Vector2 pixels) => _bump += pixels;

        /// <summary>Stops everything.</summary>
        public void Stop()
        {
            _preset = default;
            _bump = Vector2.zero;
        }

        /// <summary>
        /// Advances by <paramref name="deltaTime"/> and returns this frame's camera offset in whole
        /// pixels, each axis within ±<see cref="MaxPixels"/>.
        /// </summary>
        public Vector2Int Step(float deltaTime)
        {
            float tmod = Mathf.Max(0f, deltaTime) * REFERENCE_FPS;

            Vector2 offset = Vector2.zero;
            if (IsShaking)
            {
                float amplitude = ShakeAmplitudePixels;
                if (!_preset.VerticalOnly) offset.x = Mathf.Cos(_frames * FREQUENCY_X) * amplitude;
                offset.y = Mathf.Sin(PHASE_Y + _frames * FREQUENCY_Y) * amplitude;
                _elapsed += Mathf.Max(0f, deltaTime);
                _frames += tmod;
            }

            _bump *= Mathf.Pow(Mathf.Clamp01(BumpFriction), tmod);
            if (_bump.sqrMagnitude < 0.01f) _bump = Vector2.zero;
            offset += _bump;

            offset *= _intensity;
            return new Vector2Int(
                Mathf.Clamp(Mathf.RoundToInt(offset.x), -MaxPixels, MaxPixels),
                Mathf.Clamp(Mathf.RoundToInt(offset.y), -MaxPixels, MaxPixels));
        }
    }
}
