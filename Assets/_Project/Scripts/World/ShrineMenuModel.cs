using System.Collections.Generic;

namespace Sightless.World
{
    /// <summary>One line of the teleport menu.</summary>
    public readonly struct ShrineMenuEntry
    {
        /// <summary>Shrine id.</summary>
        public readonly string Id;
        /// <summary>Name shown.</summary>
        public readonly string Name;
        /// <summary>Order on the map (left to right).</summary>
        public readonly int Order;

        /// <summary>Creates an entry.</summary>
        public ShrineMenuEntry(string id, string name, int order)
        {
            Id = id;
            Name = name;
            Order = order;
        }
    }

    /// <summary>What confirming the menu does.</summary>
    public enum ShrineMenuAction
    {
        /// <summary>Close the menu (the Shrine stood at was chosen, or nothing).</summary>
        Close,
        /// <summary>Teleport to <see cref="ShrineMenuModel.SelectedId"/>.</summary>
        Teleport,
    }

    /// <summary>
    /// The Shrine teleport menu (GDD 5.3; DEV-14 spec B, Q9) as plain C#: the Shrines touched in this loop, in map order
    /// (left to right), the one stood at marked "(here)". It opens on "(here)"; up / down move without wrapping; confirming
    /// "(here)" closes, confirming another teleports there.
    /// </summary>
    public sealed class ShrineMenuModel
    {
        /// <summary>The mark after the Shrine stood at.</summary>
        public const string HERE = "(here)";

        private readonly List<ShrineMenuEntry> _entries = new List<ShrineMenuEntry>();

        /// <summary>True while open.</summary>
        public bool IsOpen { get; private set; }
        /// <summary>The lines, in map order.</summary>
        public IReadOnlyList<ShrineMenuEntry> Entries => _entries;
        /// <summary>Index of the line selected.</summary>
        public int Selected { get; private set; }
        /// <summary>Id of the Shrine stood at.</summary>
        public string HereId { get; private set; }
        /// <summary>Id of the line selected, or null when closed or empty.</summary>
        public string SelectedId => IsOpen && Selected >= 0 && Selected < _entries.Count ? _entries[Selected].Id : null;

        /// <summary>
        /// Opens on the Shrine <paramref name="hereId"/> with the touched Shrines <paramref name="touched"/>. The Shrine stood
        /// at is listed even when not in <paramref name="touched"/>.
        /// </summary>
        public void Open(IEnumerable<ShrineMenuEntry> touched, string hereId)
        {
            _entries.Clear();
            bool hasHere = false;
            foreach (ShrineMenuEntry e in touched)
            {
                if (e.Id == null) continue;
                bool dup = false;
                foreach (ShrineMenuEntry x in _entries) dup |= x.Id == e.Id;
                if (dup) continue;
                _entries.Add(e);
                hasHere |= e.Id == hereId;
            }
            _entries.Sort((a, b) => a.Order != b.Order ? a.Order.CompareTo(b.Order) : string.CompareOrdinal(a.Id, b.Id));
            HereId = hereId;
            Selected = 0;
            for (int i = 0; i < _entries.Count; i++)
                if (_entries[i].Id == hereId) Selected = i;
            IsOpen = true;
            if (!hasHere && hereId != null) UnityEngine.Debug.LogWarning($"[ShrineMenu] '{hereId}' is not among the touched Shrines.");
        }

        /// <summary>The label of line <paramref name="index"/>: its name, plus " (here)" for the Shrine stood at.</summary>
        public string Label(int index)
        {
            ShrineMenuEntry e = _entries[index];
            return e.Id == HereId ? $"{e.Name} {HERE}" : e.Name;
        }

        /// <summary>Moves the selection up (−1) or down (+1), stopping at the ends.</summary>
        public void Move(int direction)
        {
            if (!IsOpen || _entries.Count == 0 || direction == 0) return;
            int next = Selected + (direction < 0 ? -1 : 1);
            if (next >= 0 && next < _entries.Count) Selected = next;
        }

        /// <summary>Confirms the line selected and closes. Teleport, unless it is the Shrine stood at.</summary>
        public ShrineMenuAction Confirm(out string targetId)
        {
            targetId = SelectedId;
            IsOpen = false;
            return targetId != null && targetId != HereId ? ShrineMenuAction.Teleport : ShrineMenuAction.Close;
        }

        /// <summary>Closes without choosing (Esc).</summary>
        public void Close() => IsOpen = false;
    }
}
