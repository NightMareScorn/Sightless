using System.Collections.Generic;

namespace Sightless.Dialogue
{
    /// <summary>
    /// Lines the player has read this session (GDD 6.4, DEV-06 Q15): a line counts as read once it is fully shown. Not
    /// saved to a file yet (Save is DEV-12).
    /// </summary>
    public sealed class ReadLineSet
    {
        private readonly HashSet<string> _ids = new HashSet<string>();

        /// <summary>Number of lines read.</summary>
        public int Count => _ids.Count;

        /// <summary>True when <paramref name="id"/> was read.</summary>
        public bool Contains(string id) => id != null && _ids.Contains(id);

        /// <summary>Marks <paramref name="id"/> read.</summary>
        public void Add(string id)
        {
            if (!string.IsNullOrEmpty(id)) _ids.Add(id);
        }

        /// <summary>A copy of the ids read so far.</summary>
        public HashSet<string> Snapshot() => new HashSet<string>(_ids);

        /// <summary>Forgets everything (a new session).</summary>
        public void Clear() => _ids.Clear();
    }
}
