using UnityEngine;

namespace Sightless.CameraRig
{
    /// <summary>
    /// Bounds of one room for the camera (GDD 2.10): the view never leaves the room that contains
    /// the Disciple, and a room smaller than the view holds the camera still on that axis.
    /// Place one per room; the rectangle is centred on this object.
    /// </summary>
    public sealed class CameraRoom : MonoBehaviour
    {
        [Tooltip("Room size, u, walls included. Centred on this object.")]
        [SerializeField] private Vector2 size = new Vector2(20f, 11.25f);

        [Tooltip("Moves the followed point in this room, u (below 0 = look lower, so a deep pit is seen from its edge).")]
        [SerializeField] private float targetOffsetY;
        [Tooltip("On: the offset works only while the feet are under the height below (the lower floor of a two-storey room).")]
        [SerializeField] private bool offsetOnlyBelow;
        [Tooltip("World height of the feet, u. Used only when the box above is ticked.")]
        [SerializeField] private float offsetBelowY;

        /// <summary>Added to the height of the followed point in this room (u).</summary>
        public float TargetOffsetY => targetOffsetY;

        /// <summary>The offset for feet at this height: none on the upper floor of a room that limits it (u).</summary>
        public float TargetOffsetAt(float feetY) => offsetOnlyBelow && feetY >= offsetBelowY ? 0f : targetOffsetY;

        /// <summary>Room rectangle in world space.</summary>
        public Rect Bounds
        {
            get
            {
                Vector2 center = transform.position;
                return new Rect(center - size * 0.5f, size);
            }
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.9f);
            Gizmos.DrawWireCube(transform.position, new Vector3(size.x, size.y, 0f));
        }
    }
}
