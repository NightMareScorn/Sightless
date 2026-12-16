using UnityEngine;

namespace Sightless.CameraRig
{
    /// <summary>
    /// The slide of the camera from one room to the next (LD-02), as pure logic: when the view jumps by some distance,
    /// <see cref="Begin"/> keeps that distance as an offset and <see cref="Step"/> eases it to zero with a smoothstep. The
    /// follow camera keeps moving underneath, so the view never stops during the slide.
    /// </summary>
    public sealed class CameraRoomSlide
    {
        private Vector2 _from;
        private float _seconds;
        private float _elapsed;

        /// <summary>True while an offset is left.</summary>
        public bool IsSliding { get; private set; }
        /// <summary>The offset to add to the follow camera now (u).</summary>
        public Vector2 Offset =>
            IsSliding ? _from * (1f - CameraHoldBlend.Smooth(_elapsed / _seconds)) : Vector2.zero;

        /// <summary>Starts a slide over <paramref name="seconds"/> from <paramref name="offset"/> = old view − new view.</summary>
        public void Begin(Vector2 offset, float seconds)
        {
            _from = offset;
            _seconds = seconds;
            _elapsed = 0f;
            IsSliding = seconds > 0f;
        }

        /// <summary>Drops the rest of the slide (a cut).</summary>
        public void Cancel() => IsSliding = false;

        /// <summary>Advances by <paramref name="deltaTime"/> and returns the offset left.</summary>
        public Vector2 Step(float deltaTime)
        {
            if (!IsSliding) return Vector2.zero;
            _elapsed += Mathf.Max(0f, deltaTime);
            if (_elapsed >= _seconds) IsSliding = false;
            return Offset;
        }
    }
}
