using System;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

namespace Sightless.CameraRig
{
    /// <summary>
    /// One Cinemachine camera per room, each confined to its room by a Confiner 2D (GDD 2.10: the
    /// camera never looks outside the room; a room smaller than the view holds the camera still on
    /// that axis). This tracker raises the priority of the room that contains the Disciple. With the
    /// brain's default blend set to Cut, entering a room cuts instead of sliding.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CameraRoomTracker : MonoBehaviour
    {
        /// <summary>A room: its bounds and its camera.</summary>
        [Serializable]
        public struct Room
        {
            /// <summary>Room bounds; also the Confiner 2D shape of <see cref="Camera"/>.</summary>
            public Collider2D Bounds;
            /// <summary>The room's camera.</summary>
            public CinemachineCamera Camera;
        }

        private const int ACTIVE_PRIORITY = 10;
        private const int IDLE_PRIORITY = 0;

        [Tooltip("The Disciple (feet position decides the room).")]
        [SerializeField] private Transform player;
        [SerializeField] private Room[] rooms = Array.Empty<Room>();

        private readonly List<Rect> _rects = new List<Rect>();
        private int _current = -1;

        /// <summary>Index of the active room, or -1.</summary>
        public int CurrentRoom => _current;

        private void OnEnable() => _current = -1;

        private void LateUpdate()
        {
            if (player == null || rooms.Length == 0) return;

            _rects.Clear();
            foreach (Room r in rooms)
            {
                Bounds b = r.Bounds != null ? r.Bounds.bounds : default;
                _rects.Add(new Rect(b.min.x, b.min.y, b.size.x, b.size.y));
            }

            int next = CameraRoomSelector.Select(_rects, _current, player.position);
            if (next == _current) return;
            _current = next;
            for (int i = 0; i < rooms.Length; i++)
                if (rooms[i].Camera != null)
                    rooms[i].Camera.Priority.Value = i == _current ? ACTIVE_PRIORITY : IDLE_PRIORITY;
        }
    }
}
