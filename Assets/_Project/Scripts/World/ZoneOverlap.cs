using System.Collections.Generic;
using UnityEngine;

namespace Sightless.World
{
    /// <summary>
    /// Rectangle tests between the Disciple's body and the zones of a room (pits, spikes, SafeGround, hazard assist), as
    /// plain functions (DEV-08). The player is a Kinematic Rigidbody2D and the zones are static, so trigger callbacks are
    /// not relied on: the sensor asks these every physics step.
    /// </summary>
    public static class ZoneOverlap
    {
        /// <summary>
        /// The body box in world space: <paramref name="feet"/> is the transform origin, <paramref name="boxOffset"/> and
        /// <paramref name="boxSize"/> the BoxCollider2D's.
        /// </summary>
        public static Rect Body(Vector2 feet, Vector2 boxOffset, Vector2 boxSize) =>
            new Rect(feet + boxOffset - boxSize * 0.5f, boxSize);

        /// <summary>True when the two rectangles share area (touching edges only does not count).</summary>
        public static bool Overlaps(Rect body, Rect zone) =>
            body.xMin < zone.xMax && body.xMax > zone.xMin && body.yMin < zone.yMax && body.yMax > zone.yMin;

        /// <summary>Index of the first zone <paramref name="body"/> overlaps, or -1.</summary>
        public static int FirstOverlap(Rect body, IReadOnlyList<Rect> zones)
        {
            if (zones == null) return -1;
            for (int i = 0; i < zones.Count; i++)
                if (Overlaps(body, zones[i])) return i;
            return -1;
        }

        /// <summary>A rectangle of <paramref name="size"/> centred on <paramref name="center"/>.</summary>
        public static Rect Centered(Vector2 center, Vector2 size) => new Rect(center - size * 0.5f, size);
    }
}
