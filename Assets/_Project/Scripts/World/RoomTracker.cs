using System;
using System.Collections.Generic;
using Sightless.CameraRig;
using UnityEngine;

namespace Sightless.World
{
    /// <summary>
    /// Which <see cref="Room"/> the Disciple is in (its feet inside the room's bounds, <see cref="CameraRoomSelector"/>), and
    /// the SafeGround touched last in that room (DEV-08 spec E, F). Entering another room forgets it. Updated by
    /// <see cref="Sightless.Player.PlayerHazardSensor"/> every physics step.
    /// </summary>
    public sealed class RoomTracker : MonoBehaviour
    {
        [Tooltip("Rooms of this scene.")]
        [SerializeField] private Room[] rooms = Array.Empty<Room>();

        private readonly List<Rect> _rects = new List<Rect>();
        private int _current = -1;

        /// <summary>The player entered <paramref name="room"/> (the hook for the room-entry Echo, DEV-23).</summary>
        public event Action<Room> RoomEntered;

        /// <summary>The player's room, or null outside every room so far.</summary>
        public Room Current => _current >= 0 && _current < rooms.Length ? rooms[_current] : null;
        /// <summary>Index into the current room's SafeGrounds of the one touched last, or -1.</summary>
        public int LastTouchedSafeGround { get; private set; } = -1;
        /// <summary>The rooms.</summary>
        public IReadOnlyList<Room> Rooms => rooms;

        /// <summary>Sets the rooms (tests, builders).</summary>
        public void SetRooms(Room[] value)
        {
            rooms = value ?? Array.Empty<Room>();
            _current = -1;
            LastTouchedSafeGround = -1;
        }

        /// <summary>Finds the room of <paramref name="feet"/>; entering a new one forgets the SafeGround touched.</summary>
        public Room UpdateRoom(Vector2 feet)
        {
            _rects.Clear();
            foreach (Room r in rooms) _rects.Add(r != null ? r.Bounds : default);
            int room = CameraRoomSelector.Select(_rects, _current, feet);
            if (room != _current)
            {
                _current = room;
                LastTouchedSafeGround = -1;
                if (Current != null) RoomEntered?.Invoke(Current);
            }
            return Current;
        }

        /// <summary>The SafeGround with this index in the current room was touched.</summary>
        public void NoteTouched(int index) => LastTouchedSafeGround = index;

        /// <summary>
        /// Where to send the player after a hazard touched at <paramref name="fallPoint"/>: the SafeGround touched last,
        /// else the nearest one, else the room's door (<see cref="SafeGroundPicker"/>). With no room: the fall point.
        /// </summary>
        public Vector2 SafePointFor(Vector2 fallPoint)
        {
            Room room = Current;
            if (room == null) return fallPoint;
            IReadOnlyList<Vector2> points = room.SafePoints;
            int i = SafeGroundPicker.Pick(points, LastTouchedSafeGround, fallPoint);
            return i >= 0 ? points[i] : room.EntryPoint;
        }
    }
}
