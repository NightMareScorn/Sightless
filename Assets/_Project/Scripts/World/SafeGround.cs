using UnityEngine;

namespace Sightless.World
{
    /// <summary>
    /// A hand-placed point the Disciple is sent back to after a pit or spikes (GDD 2.6, 2.7; DEV-08 spec E). The point is
    /// this object's position (feet). Touching its zone (a box standing on the point) makes it "the SafeGround touched
    /// last" in its <see cref="Room"/>. Place it under the room.
    /// </summary>
    public sealed class SafeGround : MonoBehaviour
    {
        [Tooltip("Touch zone, u: a box this wide and tall standing on the point.")]
        [SerializeField] private Vector2 touchSize = new Vector2(2f, 2f);

        /// <summary>Feet position to put the player at.</summary>
        public Vector2 Point => transform.position;

        /// <summary>The touch zone in world space.</summary>
        public Rect TouchBounds => new Rect(Point.x - touchSize.x * 0.5f, Point.y, touchSize.x, touchSize.y);

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color32(0xe8, 0xb5, 0x4d, 0xff);
            Rect r = TouchBounds;
            Gizmos.DrawWireCube(r.center, new Vector3(r.width, r.height, 0f));
            Gizmos.DrawLine(Point + Vector2.left * 0.3f, Point + Vector2.right * 0.3f);
            Gizmos.DrawLine(Point, Point + Vector2.up * 0.6f);
        }
    }
}
