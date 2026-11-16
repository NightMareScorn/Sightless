using UnityEngine;

namespace Sightless.CameraRig
{
    /// <summary>
    /// Horizontal look-ahead by VELOCITY, not facing (GDD 2.10): turning to Parry never moves the
    /// camera. Target offset = clamp(vx × time, ±max); the offset approaches it exponentially and
    /// reaches ~95% of it after <c>settleTime</c> (three time constants). Pure; driven per frame.
    /// </summary>
    public sealed class VelocityLookahead
    {
        private float _time;
        private float _max;
        private float _settle;

        /// <summary>Current offset along x, u.</summary>
        public float Offset { get; private set; }

        /// <param name="time">Look-ahead time, s.</param>
        /// <param name="max">Cap, u.</param>
        /// <param name="settleTime">Time to reach ~95% of the target, s (0 = instant).</param>
        public VelocityLookahead(float time, float max, float settleTime) => Configure(time, max, settleTime);

        /// <summary>Changes the parameters (live tuning); keeps the current offset.</summary>
        public void Configure(float time, float max, float settleTime)
        {
            _time = Mathf.Max(0f, time);
            _max = Mathf.Max(0f, max);
            _settle = Mathf.Max(0f, settleTime);
        }

        /// <summary>The offset the look-ahead is heading for at horizontal velocity <paramref name="vx"/>.</summary>
        public float TargetFor(float vx) => Mathf.Clamp(vx * _time, -_max, _max);

        /// <summary>Advances by <paramref name="deltaTime"/> with horizontal velocity <paramref name="vx"/>; returns the offset.</summary>
        public float Step(float vx, float deltaTime)
        {
            float target = TargetFor(vx);
            if (_settle <= 0f || deltaTime <= 0f)
            {
                if (_settle <= 0f) Offset = target;
                return Offset;
            }
            float tau = _settle / 3f;
            Offset += (target - Offset) * (1f - Mathf.Exp(-deltaTime / tau));
            return Offset;
        }

        /// <summary>Snaps the offset (camera cut).</summary>
        public void Reset(float offset = 0f) => Offset = Mathf.Clamp(offset, -_max, _max);
    }
}
