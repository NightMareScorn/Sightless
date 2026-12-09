using UnityEngine;

namespace Sightless.World
{
    /// <summary>
    /// The edge of a pit or spikes (GDD 2.8): while the Disciple's body is inside, coyote time is the longer
    /// <see cref="Sightless.Player.PlayerMovementConfig.CoyoteTimeNearHazard"/> (0.13 s) through
    /// <see cref="Sightless.Player.PlayerMotor.NearHazard"/>. Centred on this object; place it under a <see cref="Room"/>.
    /// </summary>
    public sealed class HazardAssistZone : MonoBehaviour
    {
        [Tooltip("Zone size, u. Centred on this object.")]
        [SerializeField] private Vector2 size = new Vector2(2f, 2f);

        /// <summary>The zone in world space.</summary>
        public Rect Bounds => ZoneOverlap.Centered(transform.position, size);

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.9f, 0.7f, 0.3f, 0.6f);
            Gizmos.DrawWireCube(transform.position, new Vector3(size.x, size.y, 0f));
        }
    }
}
