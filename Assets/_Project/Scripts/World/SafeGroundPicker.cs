using System.Collections.Generic;
using UnityEngine;

namespace Sightless.World
{
    /// <summary>
    /// Where a pit or spikes send the Disciple back (GDD 2.6, 2.7; DEV-08 spec E), as a pure function: the SafeGround
    /// point touched last in the current room; none touched yet → the point nearest to where the player fell; no point in
    /// the room → -1 (the caller uses the room's door).
    /// </summary>
    public static class SafeGroundPicker
    {
        /// <summary>Picks a SafeGround index.</summary>
        /// <param name="points">The room's SafeGround points.</param>
        /// <param name="lastTouched">Index of the point touched last in this room, or -1.</param>
        /// <param name="fallPoint">Where the player touched the hazard.</param>
        public static int Pick(IReadOnlyList<Vector2> points, int lastTouched, Vector2 fallPoint)
        {
            if (points == null || points.Count == 0) return -1;
            if (lastTouched >= 0 && lastTouched < points.Count) return lastTouched;
            int best = 0;
            float bestDistance = float.PositiveInfinity;
            for (int i = 0; i < points.Count; i++)
            {
                float d = (points[i] - fallPoint).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = i;
                }
            }
            return best;
        }
    }
}
