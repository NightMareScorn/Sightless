using UnityEngine;

namespace Sightless.World
{
    /// <summary>What a <see cref="HazardZone"/> is.</summary>
    public enum HazardKind
    {
        /// <summary>The bottom of a pit: the player fell.</summary>
        Pit,
        /// <summary>A strip of spikes.</summary>
        Spikes,
    }

    /// <summary>
    /// A pit bottom or a strip of spikes (GDD 2.6, 2.7): touching it costs health (not an enemy attack, not judged) and
    /// sends the Disciple back to SafeGround. The rectangle is centred on this object. Place it under a <see cref="Room"/>.
    /// Detected by <see cref="Sightless.Player.PlayerHazardSensor"/> with <see cref="ZoneOverlap"/>, not by trigger callbacks.
    /// </summary>
    public sealed class HazardZone : MonoBehaviour
    {
        [SerializeField] private HazardKind kind = HazardKind.Pit;
        [Tooltip("Zone size, u. Centred on this object.")]
        [SerializeField] private Vector2 size = new Vector2(4f, 1f);

        /// <summary>Pit or spikes.</summary>
        public HazardKind Kind => kind;
        /// <summary>The zone in world space.</summary>
        public Rect Bounds => ZoneOverlap.Centered(transform.position, size);
        /// <summary>Zone size, u.</summary>
        public Vector2 Size => size;

        /// <summary>Sets the kind and size (<see cref="SpikeStrip"/>, builders).</summary>
        public void Configure(HazardKind hazardKind, Vector2 zoneSize)
        {
            kind = hazardKind;
            size = zoneSize;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = kind == HazardKind.Spikes ? new Color32(0xe0, 0x55, 0x4a, 0xff) : new Color(0.88f, 0.33f, 0.29f, 0.5f);
            Gizmos.DrawWireCube(transform.position, new Vector3(size.x, size.y, 0f));
        }
    }
}
