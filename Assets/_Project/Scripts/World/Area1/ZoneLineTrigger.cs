using Sightless.Core;
using Sightless.Dialogue;
using Sightless.Player;
using UnityEngine;

namespace Sightless.World
{
    /// <summary>
    /// Plays a dialogue line once, the first time the Disciple stands in a zone, once for each time the scene loads (DEV-15: the
    /// Disciple's reminder <c>B1-01</c> on entering R14, like the Master's opening lines). A dream wake does not play it again.
    /// If the dialogue is busy it tries again the next frame.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ZoneLineTrigger : MonoBehaviour
    {
        [Tooltip("The player's sensor: its body box.")]
        [SerializeField] private PlayerHazardSensor sensor;
        [SerializeField] private DialogueRunner dialogue;
        [Tooltip("Zone in world space (x, y, width, height).")]
        [SerializeField] private Rect zone = new Rect(397f, -4f, 6f, 6f);
        [Tooltip("Dialogue table ids, played in order.")]
        [SerializeField] private string[] lines = { "B1-01" };

        /// <summary>True once the line was played.</summary>
        public bool Played { get; private set; }

        /// <summary>The zone.</summary>
        public Rect Zone => zone;

        private void Update() => Step();

        /// <summary>One frame (Update; tests call it directly). Returns true when the line was started now.</summary>
        public bool Step()
        {
            if (Played || sensor == null || dialogue == null) return false;
            if (!ZoneOverlap.Overlaps(sensor.BodyRect, zone)) return false;
            if (!dialogue.PlaySequence(lines)) return false;
            Played = true;
            return true;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.9f, 0.8f, 0.3f, 0.7f);
            Gizmos.DrawWireCube(zone.center, new Vector3(zone.width, zone.height, 0f));
        }
    }
}
