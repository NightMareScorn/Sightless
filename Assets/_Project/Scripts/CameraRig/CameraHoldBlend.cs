using UnityEngine;

namespace Sightless.CameraRig
{
    /// <summary>
    /// The weight of a held camera point against the follow camera (LD-01 spec D: an arena locks the camera at its centre,
    /// GD-07 "small room: the camera stands still"), as pure logic. <see cref="Hold"/> eases the weight from where it is to
    /// 1 and <see cref="Release"/> back to 0, each over <see cref="BlendSeconds"/> (0.35 s) with a smoothstep, so the
    /// change is never a cut. <see cref="Snap"/> jumps to the end (the camera cut of a respawn or a teleport).
    /// </summary>
    public sealed class CameraHoldBlend
    {
        private float _progress;

        /// <summary>Creates a released blend.</summary>
        public CameraHoldBlend(float blendSeconds = 0.35f) => BlendSeconds = blendSeconds;

        /// <summary>Seconds for a full 0 → 1 or 1 → 0 blend.</summary>
        public float BlendSeconds { get; set; }
        /// <summary>True after <see cref="Hold"/>, false after <see cref="Release"/>.</summary>
        public bool IsHeld { get; private set; }
        /// <summary>Linear progress 0..1 (before the smoothstep).</summary>
        public float Progress => _progress;
        /// <summary>Weight of the held point, 0..1 (smoothstep of the progress).</summary>
        public float Weight => Smooth(_progress);

        /// <summary>Starts easing toward the held point.</summary>
        public void Hold() => IsHeld = true;

        /// <summary>Starts easing back to the follow camera.</summary>
        public void Release() => IsHeld = false;

        /// <summary>Jumps to the end of the current blend (1 when held, 0 when released).</summary>
        public void Snap() => _progress = IsHeld ? 1f : 0f;

        /// <summary>Advances by <paramref name="deltaTime"/> and returns the weight.</summary>
        public float Step(float deltaTime)
        {
            float target = IsHeld ? 1f : 0f;
            float step = BlendSeconds > 1e-5f ? Mathf.Max(0f, deltaTime) / BlendSeconds : 1f;
            _progress = Mathf.MoveTowards(_progress, target, step);
            return Weight;
        }

        /// <summary>Smoothstep 3p² − 2p³ on 0..1.</summary>
        public static float Smooth(float p)
        {
            p = Mathf.Clamp01(p);
            return p * p * (3f - 2f * p);
        }
    }
}
