using System;
using System.Collections.Generic;
using Sightless.CameraRig;
using Sightless.Combat;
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
        [Tooltip("A boss room (kept for the boss door, DEV-15). Death there follows the usual rule (DEV-14): Tea left, in " +
                 "place; none, the dream wake at the Ash Shrine.")]
        [SerializeField] private bool isBossRoom;

        private CameraRoom _bounds;
        private SafeGround[] _safeGrounds;
        private HazardZone[] _hazards;
        private HazardAssistZone[] _assists;
        private readonly List<Vector2> _safePoints = new List<Vector2>();
        private readonly HashSet<RhythmEnemy> _fallen = new HashSet<RhythmEnemy>();
        private Vector3[] _starts;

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

        /// <summary>Enemies killed in combat since the last reset (they come back at the next one).</summary>
        public IReadOnlyCollection<RhythmEnemy> Fallen => _fallen;

        private void Awake() => RecordStarts();

        private void OnEnable()
        {
            foreach (RhythmEnemy e in enemies)
                if (e != null) e.Died += OnEnemyDied;
        }

        private void OnDisable()
        {
            foreach (RhythmEnemy e in enemies)
                if (e != null) e.Died -= OnEnemyDied;
        }

        private void OnEnemyDied(RhythmEnemy enemy) => _fallen.Add(enemy);

        private void RecordStarts()
        {
            if (_starts != null && _starts.Length == enemies.Length) return;
            _starts = new Vector3[enemies.Length];
            for (int i = 0; i < enemies.Length; i++)
                if (enemies[i] != null) _starts[i] = enemies[i].transform.position;
        }

        /// <summary>
        /// The player respawned at the door with no Tea left (GDD 2.7; DEV-08 spec D): the attack turns and pending attacks
        /// are forgotten and every enemy of the room comes back at full health where it started: those still active and
        /// those killed in combat. Sandbox only: an enemy switched off by hand (keys 1/2/3) stays off.
        /// </summary>
        public void ResetRoom(CombatDirector combat)
        {
            RecordStarts();
            combat?.AttackTurns?.Clear();
            for (int i = 0; i < enemies.Length; i++)
            {
                RhythmEnemy e = enemies[i];
                if (e == null) continue;
                if (e.gameObject.activeSelf || _fallen.Contains(e)) e.ResetToStart(_starts[i]);
            }
            _fallen.Clear();
            combat?.Resolver?.Clear();
            Debug.Log($"[Room] {name} reset: enemies back at full health.", this);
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
