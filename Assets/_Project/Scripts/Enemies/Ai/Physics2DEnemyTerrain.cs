using Sightless.Player;
using UnityEngine;

namespace Sightless.Enemies
{
    /// <summary>
    /// <see cref="IEnemyAiTerrain"/> backed by Physics2D raycasts (DEV-25). The level is static colliders (BoxCollider2D,
    /// tilemaps) on <see cref="EnemyAiConfig.GroundMask"/>; one-way platforms carry a <see cref="PlatformEffector2D"/> with
    /// Use One Way (as for <see cref="Physics2DBoxCaster"/>).
    /// <list type="bullet">
    /// <item><b>Edge</b>: a ray straight down from just above the feet, under the leading foot at the new position. A one-way
    /// platform is ground.</item>
    /// <item><b>Wall</b>: two rays forward from the body centre line (low, and at half the body). A one-way platform is not a
    /// wall.</item>
    /// <item><b>Sight</b>: one horizontal ray at half the body from the enemy to the player's x; same blockers as a wall.</item>
    /// </list>
    /// Triggers, moving bodies (a Rigidbody2D that is not Static: the player) and enemy bodies (<see cref="RollThroughBody"/>)
    /// never count. No allocation per call. Single-thread only (main thread).
    /// </summary>
    /// <example><code>
    /// var terrain = new Physics2DEnemyTerrain(config, halfWidth: 0.4f, bodyHeight: 1.8f);
    /// bool ok = terrain.CanStep(x, feetY, 1, 0.05f);
    /// </code></example>
    public sealed class Physics2DEnemyTerrain : IEnemyAiTerrain
    {
        /// <summary>The down ray starts this far above the feet, so it starts outside the floor.</summary>
        private const float EDGE_RAY_LIFT = 0.1f;
        /// <summary>Extra length of the wall rays (skin).</summary>
        private const float WALL_SKIN = 0.02f;

        private readonly RaycastHit2D[] _hits = new RaycastHit2D[8];
        private ContactFilter2D _filter;

        /// <summary>Creates a probe for a body of <paramref name="halfWidth"/> × <paramref name="bodyHeight"/> (u).</summary>
        public Physics2DEnemyTerrain(EnemyAiConfig config, float halfWidth, float bodyHeight)
        {
            Config = config;
            HalfWidth = halfWidth;
            BodyHeight = bodyHeight;
            _filter = new ContactFilter2D { useTriggers = false };
            _filter.SetLayerMask(config != null ? config.GroundMask : (LayerMask)~0);
        }

        /// <summary>Probe settings (may be null: defaults).</summary>
        public EnemyAiConfig Config { get; }
        /// <summary>Half the body width (u).</summary>
        public float HalfWidth { get; set; }
        /// <summary>Body height (u).</summary>
        public float BodyHeight { get; set; }

        private float Depth => Config != null ? Config.EdgeProbeDepth : 0.3f;
        private float Inset => Config != null ? Config.EdgeProbeInset : 0.05f;
        private float LowHeight => Config != null ? Config.LowWallProbeHeight : 0.3f;

        /// <inheritdoc />
        public bool CanStep(float x, float feetY, int direction, float dx)
        {
            int dir = direction < 0 ? -1 : 1;
            float to = x + dir * Mathf.Max(0f, dx);
            var foot = new Vector2(to + dir * Mathf.Max(0f, HalfWidth - Inset), feetY + EDGE_RAY_LIFT);
            if (!Any(foot, Vector2.down, EDGE_RAY_LIFT + Depth, oneWayBlocks: true)) return false; // an edge
            float reach = HalfWidth + Mathf.Max(0f, dx) + WALL_SKIN;
            var axis = new Vector2(dir, 0f);
            if (Any(new Vector2(x, feetY + LowHeight), axis, reach, oneWayBlocks: false)) return false;
            return !Any(new Vector2(x, feetY + BodyHeight * 0.5f), axis, reach, oneWayBlocks: false);
        }

        /// <inheritdoc />
        public bool SightClear(float fromX, float toX, float feetY)
        {
            float distance = Mathf.Abs(toX - fromX);
            if (distance <= 1e-4f) return true;
            var axis = new Vector2(toX < fromX ? -1f : 1f, 0f);
            return !Any(new Vector2(fromX, feetY + BodyHeight * 0.5f), axis, distance, oneWayBlocks: false);
        }

        private bool Any(Vector2 origin, Vector2 direction, float distance, bool oneWayBlocks)
        {
            int count = Physics2D.Raycast(origin, direction, _filter, _hits, distance);
            for (int i = 0; i < count; i++)
            {
                Collider2D c = _hits[i].collider;
                if (c == null || Ignored(c)) continue;
                if (!oneWayBlocks && IsOneWay(c)) continue;
                return true;
            }
            return false;
        }

        /// <summary>True for colliders that are never ground or wall: moving bodies (the player) and enemy bodies.</summary>
        public static bool Ignored(Collider2D c)
        {
            Rigidbody2D body = c.attachedRigidbody;
            if (body != null && body.bodyType != RigidbodyType2D.Static) return true;
            return c.TryGetComponent<RollThroughBody>(out _);
        }

        /// <summary>True for a one-way platform (PlatformEffector2D with Use One Way).</summary>
        public static bool IsOneWay(Collider2D c) =>
            c.usedByEffector && c.TryGetComponent(out PlatformEffector2D effector) && effector.useOneWay;
    }
}
