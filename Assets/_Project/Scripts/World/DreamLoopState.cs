using System;
using System.Collections.Generic;

namespace Sightless.World
{
    /// <summary>
    /// What the dream loop remembers (GDD 2.6, 2.7, 5.3, 5.4; DEV-14), as plain C#. Within one loop: the Shrines touched
    /// (the Ash Shrine always is). Across loops: the shortcut doors opened and the teapots taken, and how many times the
    /// Disciple woke. <see cref="Wake"/> starts a new loop: the Shrines are forgotten, except the Ash Shrine; doors and
    /// teapots stay. Lives in the scene only (no save): entering Play again or reloading the scene starts from nothing.
    /// </summary>
    public sealed class DreamLoopState
    {
        private readonly HashSet<string> _touched = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _doors = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _teapots = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Creates the state of a first loop: only the Ash Shrine touched.</summary>
        /// <param name="ashShrineId">Id of the Ash Shrine (always touched). May be null or empty: no such Shrine.</param>
        public DreamLoopState(string ashShrineId)
        {
            AshShrineId = string.IsNullOrEmpty(ashShrineId) ? null : ashShrineId;
            if (AshShrineId != null) _touched.Add(AshShrineId);
        }

        /// <summary>Id of the Ash Shrine, or null.</summary>
        public string AshShrineId { get; }
        /// <summary>How many times the Disciple woke at the Ash Shrine.</summary>
        public int WakeCount { get; private set; }
        /// <summary>Ids of the Shrines touched in this loop (the Ash Shrine included).</summary>
        public IReadOnlyCollection<string> TouchedShrines => _touched;
        /// <summary>Ids of the shortcut doors opened.</summary>
        public IReadOnlyCollection<string> OpenedDoors => _doors;
        /// <summary>Ids of the teapots taken.</summary>
        public IReadOnlyCollection<string> TakenTeapots => _teapots;

        /// <summary>A new loop started (<see cref="Wake"/>).</summary>
        public event Action Woke;

        /// <summary>True when the Shrine <paramref name="id"/> was touched in this loop.</summary>
        public bool IsShrineTouched(string id) => id != null && _touched.Contains(id);

        /// <summary>The Disciple passed the Shrine <paramref name="id"/>. True the first time in this loop.</summary>
        public bool TouchShrine(string id) => !string.IsNullOrEmpty(id) && _touched.Add(id);

        /// <summary>True when the door <paramref name="id"/> is open.</summary>
        public bool IsDoorOpen(string id) => id != null && _doors.Contains(id);

        /// <summary>Opens the door <paramref name="id"/> for good. True the first time.</summary>
        public bool OpenDoor(string id) => !string.IsNullOrEmpty(id) && _doors.Add(id);

        /// <summary>True when the teapot <paramref name="id"/> was taken.</summary>
        public bool IsTeapotTaken(string id) => id != null && _teapots.Contains(id);

        /// <summary>Takes the teapot <paramref name="id"/> for good. True the first time.</summary>
        public bool TakeTeapot(string id) => !string.IsNullOrEmpty(id) && _teapots.Add(id);

        /// <summary>The Disciple woke at the Ash Shrine: a new loop. Shrines forgotten but the Ash Shrine; doors, teapots kept.</summary>
        public void Wake()
        {
            _touched.Clear();
            if (AshShrineId != null) _touched.Add(AshShrineId);
            WakeCount++;
            Woke?.Invoke();
        }
    }
}
