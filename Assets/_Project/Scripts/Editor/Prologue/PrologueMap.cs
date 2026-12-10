using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Sightless.EditorTools.Prologue
{
    /// <summary>
    /// The Prologue's text map (LD-01 spec B, <c>prologue_map.txt</c>) read into tiles and markers. A map row is a row
    /// number in the first three characters (the y of the tile row), one space, then one character per tile from x = −1:
    /// <c>#</c> Ground, <c>=</c> OneWay, <c>!</c> a column cell under a beam (Decor, no collider), <c>|</c> an arena wall
    /// position (not a tile), a letter a marker standing on that row (feet y = row, x = column + 0.5). Comment lines (<c>#</c> first) and the x ruler are skipped.
    /// </summary>
    public sealed class PrologueMap
    {
        /// <summary>The map file in the project.</summary>
        public const string PATH = "Assets/_Project/Scripts/Editor/Prologue/prologue_map.txt";
        /// <summary>x of the first character of a row.</summary>
        public const int FIRST_X = -1;

        private readonly Dictionary<int, string> _rows = new Dictionary<int, string>();

        /// <summary>Solid tiles (x, y).</summary>
        public HashSet<Vector2Int> Ground { get; } = new HashSet<Vector2Int>();
        /// <summary>One-way tiles (x, y).</summary>
        public HashSet<Vector2Int> OneWay { get; } = new HashSet<Vector2Int>();
        /// <summary>Column cells (x, y) under the hall beams (ART-06; Decor layer, no collider).</summary>
        public HashSet<Vector2Int> Columns { get; } = new HashSet<Vector2Int>();
        /// <summary>x of every wall mark (<c>|</c>), sorted, without repeats.</summary>
        public List<int> WallX { get; } = new List<int>();
        /// <summary>Markers by letter: (x = column + 0.5, feet y = row).</summary>
        public Dictionary<char, Vector2> Markers { get; } = new Dictionary<char, Vector2>();
        /// <summary>Lowest and highest row.</summary>
        public int MinY { get; private set; } = int.MaxValue;
        /// <summary>Highest row.</summary>
        public int MaxY { get; private set; } = int.MinValue;
        /// <summary>Highest x (exclusive) of any row.</summary>
        public int EndX { get; private set; }

        /// <summary>Reads the committed map.</summary>
        public static PrologueMap Load() => Parse(File.ReadAllText(PATH));

        /// <summary>Reads a map from its text.</summary>
        public static PrologueMap Parse(string text)
        {
            var map = new PrologueMap();
            var walls = new SortedSet<int>();
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Length < 5 || line[0] == '#' || line[3] != ' ') continue;
                if (!int.TryParse(line.Substring(0, 3).Trim(), out int y)) continue;
                string cells = line.Substring(4);
                map._rows[y] = cells;
                map.MinY = Math.Min(map.MinY, y);
                map.MaxY = Math.Max(map.MaxY, y);
                map.EndX = Math.Max(map.EndX, FIRST_X + cells.Length);
                for (int i = 0; i < cells.Length; i++)
                {
                    int x = FIRST_X + i;
                    char c = cells[i];
                    if (c == '#') map.Ground.Add(new Vector2Int(x, y));
                    else if (c == '=') map.OneWay.Add(new Vector2Int(x, y));
                    else if (c == '!') map.Columns.Add(new Vector2Int(x, y));
                    else if (c == '|') walls.Add(x);
                    else if (char.IsLetter(c))
                    {
                        if (map.Markers.ContainsKey(c)) throw new FormatException($"Marker '{c}' appears twice in the map.");
                        map.Markers[c] = new Vector2(x + 0.5f, y);
                    }
                }
            }
            if (map._rows.Count == 0) throw new FormatException("The map has no rows.");
            map.WallX.AddRange(walls);
            return map;
        }

        /// <summary>True when (x, y) is a Ground tile.</summary>
        public bool IsGround(int x, int y) => Ground.Contains(new Vector2Int(x, y));

        /// <summary>Top surface of the ground stack at column <paramref name="x"/> standing on row 0 (feet y when standing there).</summary>
        public int GroundTop(int x)
        {
            int y = 0;
            while (IsGround(x, y + 1)) y++;
            return IsGround(x, 0) ? y + 1 : int.MinValue;
        }

        /// <summary>
        /// Stretches of floor (feet y = 1) a body of <paramref name="halfWidth"/> can walk without jumping, as x ranges of
        /// its centre: columns with Ground at row 0 and nothing solid at row 1.
        /// </summary>
        public List<Vector2> FloorSegments(float halfWidth)
        {
            var list = new List<Vector2>();
            int start = int.MinValue;
            for (int x = FIRST_X; x <= EndX; x++)
            {
                bool free = x < EndX && IsGround(x, 0) && !IsGround(x, 1);
                if (free && start == int.MinValue) start = x;
                else if (!free && start != int.MinValue)
                {
                    if (x - start > 2f * halfWidth) list.Add(new Vector2(start + halfWidth, x - halfWidth));
                    start = int.MinValue;
                }
            }
            return list;
        }

        /// <summary>Runs of tiles in row <paramref name="y"/>: (xMin, xMax exclusive).</summary>
        public List<Vector2Int> Runs(HashSet<Vector2Int> tiles, int y)
        {
            var runs = new List<Vector2Int>();
            int start = int.MinValue;
            for (int x = FIRST_X; x <= EndX; x++)
            {
                bool on = tiles.Contains(new Vector2Int(x, y));
                if (on && start == int.MinValue) start = x;
                else if (!on && start != int.MinValue)
                {
                    runs.Add(new Vector2Int(start, x));
                    start = int.MinValue;
                }
            }
            return runs;
        }
    }
}
