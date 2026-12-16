using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Sightless.EditorTools.Area1
{
    /// <summary>A letter of the map: what stands there and its feet (x = column + 0.5, y = row).</summary>
    public readonly struct Area1Marker
    {
        /// <summary>The letter.</summary>
        public readonly char Letter;
        /// <summary>Feet position.</summary>
        public readonly Vector2 Feet;

        /// <summary>Creates a marker.</summary>
        public Area1Marker(char letter, Vector2 feet)
        {
            Letter = letter;
            Feet = feet;
        }

        /// <summary>The column it stands in.</summary>
        public int Column => Mathf.FloorToInt(Feet.x);
        /// <summary>The row it stands in.</summary>
        public int Row => Mathf.RoundToInt(Feet.y);
    }

    /// <summary>A run of equal tiles in one row: columns <see cref="XMin"/> to <see cref="XMax"/>, both included.</summary>
    public readonly struct Area1Run
    {
        /// <summary>The row.</summary>
        public readonly int Y;
        /// <summary>First column.</summary>
        public readonly int XMin;
        /// <summary>Last column.</summary>
        public readonly int XMax;

        /// <summary>Creates a run.</summary>
        public Area1Run(int y, int xMin, int xMax)
        {
            Y = y;
            XMin = xMin;
            XMax = xMax;
        }

        /// <summary>Tiles long.</summary>
        public int Length => XMax - XMin + 1;
        /// <summary>Middle of its bottom edge (u).</summary>
        public Vector2 BottomCentre => new Vector2((XMin + XMax + 1) * 0.5f, Y);
    }

    /// <summary>
    /// The text map of Area 1 (GD-14 with the Ash Shrine room of LD-02 added on the left) read into tiles and markers. A map
    /// row is a row number in the first four characters (the y of the tile row), one space, then one character per tile from
    /// x = <see cref="FIRST_X"/>: <c>#</c> Ground, <c>=</c> OneWay, <c>!</c> a column cell under a beam (Decor),
    /// <c>^</c> spikes, <c>X</c> a cell of the shortcut door, a letter a marker standing on that row (may repeat). Comment
    /// lines (<c>#</c> first) and the x ruler are skipped. Separate from <c>PrologueMap</c>, whose rows are one character
    /// narrower and whose markers are unique.
    /// </summary>
    public sealed class Area1Map
    {
        /// <summary>The map file in the project.</summary>
        public const string PATH = "Assets/_Project/Scripts/Editor/Area1/area1_map.txt";
        /// <summary>x of the first character of a row.</summary>
        public const int FIRST_X = -17;
        private const int NUMBER_WIDTH = 4;

        private readonly List<Area1Marker> _markers = new List<Area1Marker>();

        /// <summary>Solid tiles.</summary>
        public HashSet<Vector2Int> Ground { get; } = new HashSet<Vector2Int>();
        /// <summary>One-way tiles.</summary>
        public HashSet<Vector2Int> OneWay { get; } = new HashSet<Vector2Int>();
        /// <summary>Column cells under beams (no collider).</summary>
        public HashSet<Vector2Int> Columns { get; } = new HashSet<Vector2Int>();
        /// <summary>Spike cells.</summary>
        public HashSet<Vector2Int> Spikes { get; } = new HashSet<Vector2Int>();
        /// <summary>Cells of the shortcut door.</summary>
        public HashSet<Vector2Int> DoorCells { get; } = new HashSet<Vector2Int>();
        /// <summary>Every marker, by x.</summary>
        public IReadOnlyList<Area1Marker> Markers => _markers;
        /// <summary>Lowest row.</summary>
        public int MinY { get; private set; } = int.MaxValue;
        /// <summary>Highest row.</summary>
        public int MaxY { get; private set; } = int.MinValue;
        /// <summary>Last column.</summary>
        public int LastX { get; private set; } = FIRST_X;

        /// <summary>Reads the committed map.</summary>
        public static Area1Map Load() => Parse(File.ReadAllText(PATH));

        /// <summary>Reads a map from its text. Throws when there is no row, or a row has an unknown character.</summary>
        public static Area1Map Parse(string text)
        {
            var map = new Area1Map();
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Length <= NUMBER_WIDTH + 1 || line[0] == '#' || line[NUMBER_WIDTH] != ' ') continue;
                if (!int.TryParse(line.Substring(0, NUMBER_WIDTH).Trim(), out int y)) continue; // the ruler
                map.ReadRow(y, line.Substring(NUMBER_WIDTH + 1));
            }
            if (map.MinY > map.MaxY) throw new FormatException("The map has no rows.");
            map._markers.Sort((a, b) => a.Feet.x.CompareTo(b.Feet.x));
            return map;
        }

        private void ReadRow(int y, string cells)
        {
            MinY = Math.Min(MinY, y);
            MaxY = Math.Max(MaxY, y);
            LastX = Math.Max(LastX, FIRST_X + cells.Length - 1);
            for (int i = 0; i < cells.Length; i++)
            {
                var cell = new Vector2Int(FIRST_X + i, y);
                char c = cells[i];
                switch (c)
                {
                    case '.': break;
                    case '#': Ground.Add(cell); break;
                    case '=': OneWay.Add(cell); break;
                    case '!': Columns.Add(cell); break;
                    case '^': Spikes.Add(cell); break;
                    case 'X': DoorCells.Add(cell); break;
                    default:
                        if (!char.IsLetter(c)) throw new FormatException($"Unknown map character '{c}' at x {cell.x}, y {y}.");
                        _markers.Add(new Area1Marker(c, new Vector2(cell.x + 0.5f, y)));
                        break;
                }
            }
        }

        /// <summary>Every marker with this letter, by x.</summary>
        public Area1Marker[] All(char letter) => _markers.Where(m => m.Letter == letter).ToArray();

        /// <summary>The feet of the only marker with this letter. Throws when there is none or more than one.</summary>
        public Vector2 One(char letter)
        {
            Area1Marker[] all = All(letter);
            if (all.Length != 1) throw new FormatException($"Map marker '{letter}': {all.Length} found, expected 1.");
            return all[0].Feet;
        }

        /// <summary>True when (x, y) is a Ground tile. Outside the map counts as Ground.</summary>
        public bool IsGround(int x, int y) =>
            x < FIRST_X || x > LastX || y < MinY || y > MaxY || Ground.Contains(new Vector2Int(x, y));

        /// <summary>True when feet may stand in cell (x, y): room for a body, no spikes, a Ground or OneWay tile below.</summary>
        public bool CanStand(int x, int y) =>
            !IsGround(x, y) && !IsGround(x, y + 1) && !Spikes.Contains(new Vector2Int(x, y))
            && (IsGround(x, y - 1) || OneWay.Contains(new Vector2Int(x, y - 1)));

        /// <summary>The runs of <paramref name="tiles"/>, row by row from the bottom, left to right.</summary>
        public static List<Area1Run> Runs(HashSet<Vector2Int> tiles)
        {
            var runs = new List<Area1Run>();
            foreach (Vector2Int c in tiles.OrderBy(t => t.y).ThenBy(t => t.x))
            {
                if (tiles.Contains(c + Vector2Int.left)) continue;
                int end = c.x;
                while (tiles.Contains(new Vector2Int(end + 1, c.y))) end++;
                runs.Add(new Area1Run(c.y, c.x, end));
            }
            return runs;
        }
    }
}
