using UnityEngine;

namespace Sightless.CameraRig
{
    /// <summary>
    /// Cinemachine Position Composer settings derived from <see cref="CameraConfig"/> (units → screen
    /// fractions). Cinemachine's screen space runs y DOWN: +0.5 is the bottom edge, so "feet below
    /// centre" is a positive y. Hard limits are centred on the screen, not on the target, so their
    /// (normalised) offset cancels the screen position.
    /// </summary>
    public readonly struct CameraFraming
    {
        /// <summary>Target screen position; 0 = centre, ±0.5 = edge, y down.</summary>
        public readonly Vector2 ScreenPosition;
        /// <summary>Dead zone size, fraction of the screen.</summary>
        public readonly Vector2 DeadZoneSize;
        /// <summary>Hard limit size, fraction of the screen.</summary>
        public readonly Vector2 HardLimitSize;
        /// <summary>Cinemachine hard limit offset, normalised to −1..1 (see <see cref="CameraFramingMath"/>).</summary>
        public readonly Vector2 HardLimitOffset;

        /// <summary>Creates a framing.</summary>
        public CameraFraming(Vector2 screenPosition, Vector2 deadZoneSize, Vector2 hardLimitSize, Vector2 hardLimitOffset)
        {
            ScreenPosition = screenPosition;
            DeadZoneSize = deadZoneSize;
            HardLimitSize = hardLimitSize;
            HardLimitOffset = hardLimitOffset;
        }
    }

    /// <summary>Pure conversion from GDD 2.10 units to Cinemachine composition.</summary>
    public static class CameraFramingMath
    {
        /// <summary>
        /// Computes the composition. <paramref name="lookaheadMax"/> widens the side margin of the
        /// tracked point, because the camera tracks the Disciple plus look-ahead: keeping that point
        /// within ±(halfWidth − margin − lookaheadMax) keeps the Disciple at least
        /// <paramref name="sideMargin"/> from either edge.
        /// </summary>
        public static CameraFraming Compute(float viewWidth, float viewHeight, float feetBelowCenter,
            float deadZoneWidth, float deadZoneHeight, float sideMargin, float verticalMargin, float lookaheadMax)
        {
            float screenY = feetBelowCenter / viewHeight;
            var deadZone = new Vector2(deadZoneWidth / viewWidth, deadZoneHeight / viewHeight);

            float hardW = Mathf.Max(0f, viewWidth - 2f * (sideMargin + lookaheadMax)) / viewWidth;
            float hardH = Mathf.Max(0f, viewHeight - 2f * verticalMargin) / viewHeight;
            // Hard limits must contain the dead zone (Cinemachine clamps them up otherwise).
            var hard = new Vector2(Mathf.Max(hardW, deadZone.x), Mathf.Max(hardH, deadZone.y));

            // Cinemachine's offset is normalised: it moves the hard limits by
            // offset × 0.5 × (hardSize − deadZoneSize). Solve for a shift of −screenY (back to centre).
            float travelY = 0.5f * (hard.y - deadZone.y);
            float offsetY = travelY > 1e-6f ? Mathf.Clamp(-screenY / travelY, -1f, 1f) : 0f;

            return new CameraFraming(new Vector2(0f, screenY), deadZone, hard, new Vector2(0f, offsetY));
        }

        /// <summary>Computes the composition from a config asset.</summary>
        public static CameraFraming Compute(CameraConfig c) => Compute(c.ViewWidth, c.ViewHeight,
            c.FeetBelowCenter, c.DeadZoneWidth, c.DeadZoneHeight, c.HardMarginSide, c.HardMarginVertical, c.LookaheadMax);
    }
}
