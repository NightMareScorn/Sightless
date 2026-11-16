using System.Collections.Generic;
using UnityEngine;

namespace Sightless.CameraRig
{
    /// <summary>
    /// Picks the camera room that contains a point (GDD 2.10: the camera never looks outside the
    /// current room). Pure. The current room is kept while the point is still inside it, so a point
    /// on the shared edge of two rooms does not flicker between them.
    /// </summary>
    public static class CameraRoomSelector
    {
        /// <summary>
        /// Returns the index of the room for <paramref name="point"/>: <paramref name="current"/> if it
        /// still contains the point, else the first room that does, else <paramref name="current"/>
        /// (outside every room: keep the last one; -1 if none yet).
        /// </summary>
        public static int Select(IReadOnlyList<Rect> rooms, int current, Vector2 point)
        {
            if (current >= 0 && current < rooms.Count && rooms[current].Contains(point)) return current;
            for (int i = 0; i < rooms.Count; i++)
                if (rooms[i].Contains(point)) return i;
            return current;
        }
    }
}
