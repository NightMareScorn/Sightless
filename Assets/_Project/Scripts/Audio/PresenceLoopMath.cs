using UnityEngine;

namespace Sightless.Audio
{
    /// <summary>
    /// Where a looping presence sound (the teapot's boiling, DEV-14 spec D) sits for the ear, as pure functions: its pan
    /// follows the combat pan law of GDD 3.3 (<see cref="CueSpatializer.Pan"/>), eased to the centre within
    /// <see cref="CENTRE_EASE_UNITS"/> so it does not flip sides when the Disciple stands on it; its loudness is full within
    /// the near distance and fades (linearly in dB, to <see cref="FLOOR_DB"/>) to silence at the far distance.
    /// </summary>
    public static class PresenceLoopMath
    {
        /// <summary>Within this |dx| (u) the pan eases to the centre.</summary>
        public const float CENTRE_EASE_UNITS = 1f;
        /// <summary>Loudness just before the far distance (dB); silent from there.</summary>
        public const float FLOOR_DB = -40f;

        /// <summary>Pan for a source <paramref name="dx"/> u right of the player (negative = left).</summary>
        public static float Pan(float dx, in SpatialAudioSettings spatial, bool swapStereo = false)
        {
            float pan = CueSpatializer.Pan(dx, 1, spatial) * Mathf.Clamp01(Mathf.Abs(dx) / CENTRE_EASE_UNITS);
            return swapStereo ? -pan : pan;
        }

        /// <summary>Gain in dB at <paramref name="distance"/>: 0 within <paramref name="near"/>, falling to the floor at <paramref name="far"/>.</summary>
        public static float GainDb(float distance, float near, float far)
        {
            if (distance <= near) return 0f;
            if (distance >= far || far <= near) return float.NegativeInfinity;
            return FLOOR_DB * (distance - near) / (far - near);
        }

        /// <summary>Linear volume 0..1 at <paramref name="distance"/> (0 at and beyond <paramref name="far"/>).</summary>
        public static float Volume(float distance, float near, float far)
        {
            float db = GainDb(distance, near, far);
            return float.IsNegativeInfinity(db) ? 0f : CueSpatializer.DbToLinear(db);
        }
    }
}
