using System.Collections.Generic;
using Sightless.Player;
using UnityEngine;

namespace Sightless.Tests.Player
{
    /// <summary>
    /// Test double for <see cref="IBoxCaster"/>: static axis-aligned rectangles and exact
    /// axis-aligned sweeps, so mover tests need no Unity physics. One-way platforms block
    /// only downward sweeps that start fully above them, like <see cref="Physics2DBoxCaster"/>.
    /// </summary>
    internal sealed class FakeBoxWorld : IBoxCaster
    {
        private const float EPS = 1e-5f;
        private readonly List<Rect> _solids = new List<Rect>();
        private readonly List<Rect> _oneWays = new List<Rect>();

        /// <summary>Adds a solid from (xMin, yMin) to (xMax, yMax).</summary>
        public FakeBoxWorld Add(float xMin, float yMin, float xMax, float yMax)
        {
            _solids.Add(Rect.MinMaxRect(xMin, yMin, xMax, yMax));
            return this;
        }

        /// <summary>Adds a one-way platform from (xMin, yMin) to (xMax, yMax).</summary>
        public FakeBoxWorld AddOneWay(float xMin, float yMin, float xMax, float yMax)
        {
            _oneWays.Add(Rect.MinMaxRect(xMin, yMin, xMax, yMax));
            return this;
        }

        public bool Cast(Vector2 center, Vector2 size, Vector2 direction, float distance, out float hitDistance) =>
            CastAgainst(_solids, center, size, direction, distance, out hitDistance);

        public bool CastDown(Vector2 center, Vector2 size, float distance, bool includeOneWay,
            out float hitDistance, out bool hitIsOneWay)
        {
            CastAgainst(_solids, center, size, Vector2.down, distance, out float solid);
            float oneWay = float.PositiveInfinity;
            if (includeOneWay)
                CastAgainst(_oneWays, center, size, Vector2.down, distance, out oneWay);

            hitDistance = Mathf.Min(solid, oneWay);
            hitIsOneWay = oneWay < solid;
            return !float.IsPositiveInfinity(hitDistance);
        }

        private static bool CastAgainst(List<Rect> rects, Vector2 center, Vector2 size, Vector2 direction,
            float distance, out float hitDistance)
        {
            var box = new Rect(center - size * 0.5f, size);
            hitDistance = float.PositiveInfinity;

            foreach (Rect s in rects)
            {
                float gap;
                if (direction.x > 0f && Overlaps(box.yMin, box.yMax, s.yMin, s.yMax) && s.xMin >= box.xMax - EPS)
                    gap = s.xMin - box.xMax;
                else if (direction.x < 0f && Overlaps(box.yMin, box.yMax, s.yMin, s.yMax) && s.xMax <= box.xMin + EPS)
                    gap = box.xMin - s.xMax;
                else if (direction.y > 0f && Overlaps(box.xMin, box.xMax, s.xMin, s.xMax) && s.yMin >= box.yMax - EPS)
                    gap = s.yMin - box.yMax;
                else if (direction.y < 0f && Overlaps(box.xMin, box.xMax, s.xMin, s.xMax) && s.yMax <= box.yMin + EPS)
                    gap = box.yMin - s.yMax;
                else
                    continue;

                gap = Mathf.Max(0f, gap);
                if (gap <= distance && gap < hitDistance) hitDistance = gap;
            }

            return !float.IsPositiveInfinity(hitDistance);
        }

        private static bool Overlaps(float aMin, float aMax, float bMin, float bMax) =>
            aMin < bMax - EPS && aMax > bMin + EPS;
    }
}
