using System.Collections.Generic;
using UnityEngine;

namespace Sightless.Player
{
    /// <summary>
    /// <see cref="IBoxCaster"/> backed by <see cref="Physics2D.BoxCast(Vector2, Vector2, float, Vector2, ContactFilter2D, RaycastHit2D[], float)"/>.
    /// Ignores triggers and the mover's own colliders. A collider with
    /// <see cref="Collider2D.usedByEffector"/> and a <see cref="PlatformEffector2D"/> whose
    /// <see cref="PlatformEffector2D.useOneWay"/> is on counts as a one-way platform (top
    /// surface only, rotational offset assumed 0). Colliders marked with
    /// <see cref="RollThroughBody"/> are skipped while <see cref="IgnoreRollThroughBodies"/> is on.
    /// </summary>
    public sealed class Physics2DBoxCaster : IBoxCaster
    {
        /// <summary>A one-way hit this close is an overlap at the start of the sweep: the box is inside the platform.</summary>
        private const float OVERLAP_DISTANCE = 1e-4f;

        private readonly Rigidbody2D _self;
        private readonly RaycastHit2D[] _hits = new RaycastHit2D[16];
        private readonly List<Collider2D> _overlaps = new List<Collider2D>(8);
        private ContactFilter2D _filter;

        /// <summary>Creates a caster that hits layers in <paramref name="mask"/>, skipping colliders attached to <paramref name="self"/>.</summary>
        public Physics2DBoxCaster(Rigidbody2D self, LayerMask mask)
        {
            _self = self;
            _filter = new ContactFilter2D { useTriggers = false };
            _filter.SetLayerMask(mask);
        }

        /// <summary>While true, <see cref="RollThroughBody"/> colliders (enemy bodies) do not block (GDD 2.2 roll).</summary>
        public bool IgnoreRollThroughBodies { get; set; }

        /// <inheritdoc />
        public bool Cast(Vector2 center, Vector2 size, Vector2 direction, float distance, out float hitDistance)
        {
            int count = Physics2D.BoxCast(center, size, 0f, direction, _filter, _hits, distance);

            hitDistance = float.PositiveInfinity;
            bool blocked = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = _hits[i];
                if (Skip(hit) || IsOneWay(hit.collider))
                    continue;
                if (hit.distance < hitDistance)
                {
                    hitDistance = hit.distance;
                    blocked = true;
                }
            }

            return blocked;
        }

        /// <inheritdoc />
        public bool CastDown(Vector2 center, Vector2 size, float distance, bool includeOneWay,
            out float hitDistance, out bool hitIsOneWay)
        {
            int count = Physics2D.BoxCast(center, size, 0f, Vector2.down, _filter, _hits, distance);

            float solid = float.PositiveInfinity;
            float oneWay = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = _hits[i];
                if (Skip(hit))
                    continue;

                if (IsOneWay(hit.collider))
                {
                    // Only a box that starts above the platform lands on it; one inside it falls on.
                    if (!includeOneWay || hit.distance <= OVERLAP_DISTANCE)
                        continue;
                    oneWay = Mathf.Min(oneWay, hit.distance);
                }
                else
                {
                    solid = Mathf.Min(solid, hit.distance);
                }
            }

            hitDistance = Mathf.Min(solid, oneWay);
            hitIsOneWay = oneWay < solid;
            return !float.IsPositiveInfinity(hitDistance);
        }

        /// <summary>
        /// True if a box of <paramref name="size"/> at <paramref name="center"/> overlaps a
        /// <see cref="RollThroughBody"/>; used to keep pass-through on until a roll that ended
        /// inside an enemy has walked out of it.
        /// </summary>
        public bool OverlapsRollThroughBody(Vector2 center, Vector2 size)
        {
            int count = Physics2D.OverlapBox(center, size, 0f, _filter, _overlaps);
            for (int i = 0; i < count; i++)
            {
                Collider2D col = _overlaps[i];
                if (col.attachedRigidbody != null && col.attachedRigidbody == _self)
                    continue;
                if (col.TryGetComponent<RollThroughBody>(out _))
                    return true;
            }

            return false;
        }

        private bool Skip(in RaycastHit2D hit)
        {
            if (hit.rigidbody != null && hit.rigidbody == _self)
                return true;
            return IgnoreRollThroughBodies && hit.collider.TryGetComponent<RollThroughBody>(out _);
        }

        private static bool IsOneWay(Collider2D col) =>
            col.usedByEffector
            && col.TryGetComponent(out PlatformEffector2D effector)
            && effector.useOneWay;
    }
}
