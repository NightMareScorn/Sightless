using System;
using System.Collections.Generic;
using Sightless.CameraRig;
using Sightless.Core;
using Sightless.Enemies;
using UnityEngine;

namespace Sightless.World
{
    /// <summary>
    /// The smallest room the health rules need (DEV-08 spec F; GDD 2.6, 2.7): its bounds (the <see cref="CameraRoom"/> on
    /// the same object), its door (where the Disciple comes back with no Tea left), its enemies (reset then), and the
    /// <see cref="SafeGround"/> points, <see cref="HazardZone"/>s and <see cref="HazardAssistZone"/>s placed under it.
    /// No real doors or room changes yet (a later level task): the player's room is the one its feet are in
    /// (<see cref="RoomTracker"/>).
    /// </summary>
    [RequireComponent(typeof(CameraRoom))]
    [DisallowMultipleComponent]
    public sealed class Room : MonoBehaviour
    {
        [Tooltip("The door the player entered by: the respawn point when no Tea is left (GDD 2.7). Empty = this object.")]
        [OptionalReference]
        [SerializeField] private Transform entry;
        [Tooltip("Enemies of this room: brought back at full health where they started when the room resets.")]
        [SerializeField] private RhythmEnemy[] enemies = Array.Empty<RhythmEnemy>();
        [Tooltip("A boss room: death sends the player to the Shrine before the boss door (GDD 2.7; DEV-12, not built yet).")]
        [SerializeField] private bool isBossRoom;

        private CameraRoom _bounds;
        private SafeGround[] _safeGrounds;
        private HazardZone[] _hazards;
        private HazardAssistZone[] _assists;
        private readonly List<Vector2> _safePoints = new List<Vector2>();

        /// <summary>The room rectangle (the CameraRoom's).</summary>
        public Rect Bounds => (_bounds != null ? _bounds : _bounds = GetComponent<CameraRoom>()).Bounds;
        /// <summary>Feet position of the door.</summary>
        public Vector2 EntryPoint => entry != null ? (Vector2)entry.position : (Vector2)transform.position;
        /// <summary>True for a boss room.</summary>
        public bool IsBossRoom => isBossRoom;
        /// <summary>Enemies of the room.</summary>
        public IReadOnlyList<RhythmEnemy> Enemies => enemies;
        /// <summary>SafeGround points under the room, in hierarchy order.</summary>
        public IReadOnlyList<SafeGround> SafeGrounds => _safeGrounds ??= GetComponentsInChildren<SafeGround>(true);
        /// <summary>Pits and spikes under the room.</summary>
        public IReadOnlyList<HazardZone> Hazards => _hazards ??= GetComponentsInChildren<HazardZone>(true);
        /// <summary>Hazard assist zones under the room.</summary>
        public IReadOnlyList<HazardAssistZone> AssistZones => _assists ??= GetComponentsInChildren<HazardAssistZone>(true);

        /// <summary>The SafeGround points (feet positions), same order as <see cref="SafeGrounds"/>.</summary>
        public IReadOnlyList<Vector2> SafePoints
        {
            get
            {
                _safePoints.Clear();
                foreach (SafeGround s in SafeGrounds) _safePoints.Add(s.Point);
                return _safePoints;
            }
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.45f, 0.78f, 0.85f, 0.9f);
            Vector2 e = EntryPoint;
            Gizmos.DrawLine(e, e + Vector2.up * 1.8f);
            Gizmos.DrawWireCube(e + Vector2.up * 0.9f, new Vector3(0.8f, 1.8f, 0f));
        }
    }
}
