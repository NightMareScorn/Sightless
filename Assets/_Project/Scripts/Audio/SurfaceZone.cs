using UnityEngine;

namespace Sightless.Audio
{
    /// <summary>
    /// An area that sets the footstep surface of whoever stands in it (AUD-04): put it on a trigger collider over a floor that is
    /// not a one-way platform but should sound like one, e.g. the wooden deck of the R8 broken bridge. The query lives in
    /// <see cref="SurfaceProbe"/>.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider2D))]
    public sealed class SurfaceZone : MonoBehaviour
    {
        [SerializeField] private PresenceSurface surface = PresenceSurface.Wood;

        /// <summary>The surface inside this zone.</summary>
        public PresenceSurface Surface => surface;

        /// <summary>Sets the surface (Editor tool, tests).</summary>
        public void Set(PresenceSurface value) => surface = value;

        private void Reset()
        {
            var c = GetComponent<Collider2D>();
            if (c != null) c.isTrigger = true;
        }
    }

    /// <summary>
    /// The one place that says what surface feet are on (AUD-04): Wood on a one-way platform (a <see cref="PlatformEffector2D"/>
    /// with Use One Way) or inside a <see cref="SurfaceZone"/> set to Wood, else Stone. Enemy presence uses it; the Disciple's
    /// steps (AUD-05) can too. Single-thread only (main thread); no allocation per call.
    /// </summary>
    public sealed class SurfaceProbe
    {
        private const float RAY_LIFT = 0.1f;
        private const float RAY_LENGTH = 0.5f;

        private readonly RaycastHit2D[] _hits = new RaycastHit2D[6];
        private readonly Collider2D[] _overlaps = new Collider2D[6];

        /// <summary>The surface under <paramref name="feet"/> (world position of the feet).</summary>
        public PresenceSurface At(Vector3 feet)
        {
            var point = new Vector2(feet.x, feet.y + RAY_LIFT);
            if (InWoodZone(point)) return PresenceSurface.Wood;

            var filter = new ContactFilter2D { useTriggers = false };
            int n = Physics2D.Raycast(point, Vector2.down, filter, _hits, RAY_LENGTH);
            float best = float.MaxValue;
            bool oneWay = false;
            for (int i = 0; i < n; i++)
            {
                Collider2D c = _hits[i].collider;
                if (c == null || c.attachedRigidbody != null && c.attachedRigidbody.bodyType != RigidbodyType2D.Static) continue;
                if (c.GetComponentInParent<Sightless.Enemies.RhythmEnemy>() != null || _hits[i].distance >= best) continue; // not a body
                best = _hits[i].distance;
                oneWay = IsOneWay(c);
            }
            return Choose(oneWay, false);
        }

        private bool InWoodZone(Vector2 point)
        {
            var filter = new ContactFilter2D { useTriggers = true };
            int n = Physics2D.OverlapPoint(point, filter, _overlaps);
            for (int i = 0; i < n; i++)
                if (_overlaps[i] != null && _overlaps[i].TryGetComponent(out SurfaceZone zone) && zone.Surface == PresenceSurface.Wood)
                    return true;
            return false;
        }

        /// <summary>The surface choice: Wood on a one-way platform or in a wood zone, else Stone.</summary>
        public static PresenceSurface Choose(bool onOneWay, bool inWoodZone) =>
            onOneWay || inWoodZone ? PresenceSurface.Wood : PresenceSurface.Stone;

        /// <summary>True when <paramref name="c"/> is a one-way platform (a PlatformEffector2D with Use One Way).</summary>
        public static bool IsOneWay(Collider2D c) =>
            c != null && c.TryGetComponent(out PlatformEffector2D effector) && effector.useOneWay;
    }
}
