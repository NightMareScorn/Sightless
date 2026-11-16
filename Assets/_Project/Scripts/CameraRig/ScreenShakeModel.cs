using System;
using UnityEngine;

namespace Sightless.CameraRig
{
    /// <summary>
    /// Screen shake of GDD 2.10, pure: amplitude in whole pixels, linear decay to zero, no repeat.
    /// A new shake REPLACES the current one (never adds), and every axis is capped. The offset
    /// changes sign at random each step so the world jitters around its rest position.
    /// Only the world camera uses it; the HUD is drawn in screen space and never moves.
    /// </summary>
    public sealed class ScreenShakeModel
    {
        private readonly System.Random _rng;
        private ShakePreset _preset;
        private float _elapsed;
        private float _scale = 1f;

        /// <param name="seed">Seed for the jitter signs (deterministic tests).</param>
        public ScreenShakeModel(int seed = 1) => _rng = new System.Random(seed);

        /// <summary>Per-axis cap, pixels.</summary>
        public int MaxPixels { get; set; } = 3;

        /// <summary>Settings "Screen shake": 0, 0.5 or 1 (any 0..1 works).</summary>
        public float Intensity
        {
            get => _scale;
            set => _scale = Mathf.Clamp01(value);
        }

        /// <summary>True while a shake is running.</summary>
        public bool IsShaking => _preset.DurationSeconds > 0f && _elapsed < _preset.DurationSeconds;

        /// <summary>Starts <paramref name="preset"/>, replacing any running shake.</summary>
        public void Start(ShakePreset preset)
        {
            _preset = preset;
            _elapsed = 0f;
        }

        /// <summary>Stops shaking.</summary>
        public void Stop() => _preset = default;

        /// <summary>Amplitude in pixels at the current time, after decay, intensity and cap; whole number.</summary>
        public int CurrentAmplitudePixels()
        {
            if (!IsShaking) return 0;
            float decay = 1f - _elapsed / _preset.DurationSeconds;
            float px = _preset.AmplitudePixels * decay * _scale;
            return Math.Min(MaxPixels, Mathf.RoundToInt(px));
        }

        /// <summary>
        /// Advances by <paramref name="deltaTime"/> and returns this step's offset in whole pixels
        /// (x, y), each axis within ±amplitude. Returns zero once the shake has decayed.
        /// </summary>
        public Vector2Int Step(float deltaTime)
        {
            int a = CurrentAmplitudePixels();
            if (IsShaking) _elapsed += Mathf.Max(0f, deltaTime);
            if (a == 0) return Vector2Int.zero;

            int x = _preset.VerticalOnly ? 0 : (_rng.Next(2) == 0 ? -a : a);
            int y = _rng.Next(2) == 0 ? -a : a;
            return new Vector2Int(x, y);
        }
    }
}
