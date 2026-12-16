using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sightless.EditorTools.Area1
{
    /// <summary>A room of Area 1: its empty cells, as GD-14 lists them, and the rectangle used for the camera.</summary>
    public readonly struct Area1Room
    {
        /// <summary>Id (R_Ash, R0 …).</summary>
        public readonly string Id;
        /// <summary>Name of GD-14, in English.</summary>
        public readonly string Name;
        /// <summary>First and last empty column, lowest and highest empty row (all included).</summary>
        public readonly int XMin, YMin, XMax, YMax;
        /// <summary>Row of its lowest spikes when they lie under <see cref="YMin"/>, else <see cref="YMin"/>.</summary>
        public readonly int Bottom;
        /// <summary>Camera target moved by this in the room, so a deep pit is seen from its edge (u; ≤ 0).</summary>
        public readonly float CameraOffsetY;

        /// <summary>Creates a room.</summary>
        public Area1Room(string id, string name, int xMin, int xMax, int yMin, int yMax, int? pit = null,
            float cameraOffsetY = 0f)
        {
            Id = id;
            Name = name;
            XMin = xMin;
            XMax = xMax;
            YMin = yMin;
            YMax = yMax;
            Bottom = pit ?? yMin;
            CameraOffsetY = cameraOffsetY;
        }

        /// <summary>The room with its pits and one tile of wall all around (u): Room and CameraRoom.</summary>
        public Rect Bounds => Rect.MinMaxRect(XMin - 1, Bottom - 1, XMax + 2, YMax + 2);

        /// <summary>True when the cell is one of its empty cells (pits included).</summary>
        public bool ContainsCell(int x, int y) => x >= XMin && x <= XMax && y >= Bottom && y <= YMax;
    }

    /// <summary>The patrol of one Saber or Spearman, found by its letter and column on the map.</summary>
    public readonly struct Area1Patrol
    {
        /// <summary>Map letter (<c>s</c> or <c>p</c>).</summary>
        public readonly char Letter;
        /// <summary>Map column of the enemy.</summary>
        public readonly int Column;
        /// <summary>First and last column it walks.</summary>
        public readonly int From, To;

        /// <summary>Creates a patrol.</summary>
        public Area1Patrol(char letter, int column, int from, int to)
        {
            Letter = letter;
            Column = column;
            From = from;
            To = to;
        }
    }

    /// <summary>
    /// The numbers of Area 1 the text map does not hold (LD-02), in one place to tune: rooms, Tell 1 lead per room, patrols
    /// and the SafeGround exceptions. Read by <c>Area1Builder</c> once; afterwards the scene is edited by hand.
    /// </summary>
    public static class Area1Data
    {
        /// <summary>Lead of the first room with an enemy (s; GDD 5.5).</summary>
        public const float FIRST_LEAD = 1.40f;
        /// <summary>Each next room with an enemy is this much shorter (s).</summary>
        public const float LEAD_STEP = 0.03f;

        /// <summary>Every room, left to right along the way.</summary>
        public static readonly Area1Room[] ROOMS =
        {
            new Area1Room("R_Ash", "Ash Shrine", -15, -1, 0, 7),
            new Area1Room("R0", "Courtyard gate", 1, 14, 0, 7),
            new Area1Room("R1", "Front yard", 15, 38, 0, 8),
            new Area1Room("R2", "Training yard", 39, 68, 0, 14),
            // Offsets: the pits of R3, R8 and R9 are 6 to 8 u deep, and their spikes must be seen from the edge.
            new Area1Room("R3", "Burnt corridor", 69, 118, 9, 19, pit: 3, cameraOffsetY: -1.5f),
            new Area1Room("R4", "Courtyard Shrine", 119, 136, 9, 15),
            new Area1Room("R5", "Sunken well", 124, 140, -18, 7),
            new Area1Room("R6", "Branch A: spike columns", 86, 121, -14, -4),
            new Area1Room("R7", "Branch A: tea store", 74, 85, -8, -2),
            new Area1Room("R8", "Broken bridge", 141, 180, -18, -6, pit: -26, cameraOffsetY: -3.5f),
            new Area1Room("R9", "Two-storey ruins", 181, 230, -11, 2, pit: -18, cameraOffsetY: -2.4f),
            new Area1Room("R10", "Arena", 195, 240, 4, 18),
            new Area1Room("R11", "Shortcut", 138, 194, 9, 12),
            new Area1Room("R12", "Low corridor", 241, 264, 4, 6),
            new Area1Room("R15", "Tiled roof", 265, 304, 4, 20),
            new Area1Room("R16", "Burnt store", 305, 338, -4, 16),
            new Area1Room("R17", "Back yard", 339, 372, -4, 4, pit: -8),
            new Area1Room("R13", "Rest", 373, 396, -4, 5),
            new Area1Room("R14", "Gate of The Gatekeeper", 397, 402, -4, 1),
        };

        /// <summary>
        /// Rooms under the ground where no sky may show: a Night block fills each one behind the tiles. The well (R5) and the
        /// ruins (R9) are covered up to the floor of the room above, so the edge hides in the hole. R8 lies wholly under the
        /// background's own Underground block and needs none.
        /// </summary>
        public static readonly string[] CAVE_ROOMS = { "R5", "R6", "R7", "R9" };

        /// <summary>The rooms with enemies, in the order the player meets them: the lead shortens along it.</summary>
        public static readonly string[] LEAD_ROOMS =
            { "R1", "R2", "R3", "R5", "R6", "R8", "R9", "R10", "R12", "R15", "R16" };

        /// <summary>Patrols of the Sabers and Spearmen, by map column (a Dart Thrower stands still).</summary>
        public static readonly Area1Patrol[] PATROLS =
        {
            new Area1Patrol('s', 30, 20, 36),    // R1
            new Area1Patrol('p', 50, 42, 56),    // R2
            new Area1Patrol('p', 78, 71, 82),    // R3
            new Area1Patrol('s', 97, 97, 110),   // R3, at the edge of the pit
            new Area1Patrol('s', 133, 126, 140), // R5
            new Area1Patrol('p', 156, 153, 159), // R8
            new Area1Patrol('p', 200, 185, 216), // R9, lower
            new Area1Patrol('s', 206, 202, 212), // R10 (plan Q6)
            new Area1Patrol('s', 212, 190, 225), // R9, upper
            new Area1Patrol('p', 218, 213, 224), // R10 (plan Q6)
            new Area1Patrol('p', 253, 245, 262), // R12
            new Area1Patrol('s', 292, 291, 298), // R15
            new Area1Patrol('s', 312, 306, 316), // R16
            new Area1Patrol('p', 326, 322, 337), // R16
        };

        /// <summary>A cell the map leaves open and the builder fills: the lintel over the arena's left door (plan Q4).</summary>
        public static readonly Vector2Int ARENA_LINTEL = new Vector2Int(194, 12);
        /// <summary>Cell of the arena's left door (1 × 3 u, standing on this row).</summary>
        public static readonly Vector2Int ARENA_LEFT_DOOR = new Vector2Int(194, 9);
        /// <summary>Cell of the arena's right door, the mouth of R12.</summary>
        public static readonly Vector2Int ARENA_RIGHT_DOOR = new Vector2Int(241, 4);

        /// <summary>
        /// Right-hand SafeGround placed by hand, by the first column of the spike run: R3 away from the Saber at the edge,
        /// R8 on the last stretch of the bridge (its real right bank is a step 3 u higher).
        /// </summary>
        public static readonly IReadOnlyDictionary<int, Vector2> RIGHT_SAFE_GROUND = new Dictionary<int, Vector2>
        {
            { 88, new Vector2(99.5f, 9f) },
            { 149, new Vector2(165.5f, -18f) },
        };

        /// <summary>Lead of Tell 1 in a room (s): 1.40 in R1, 0.03 less in each next room with an enemy.</summary>
        public static float LeadOf(string roomId)
        {
            int i = Array.IndexOf(LEAD_ROOMS, roomId);
            if (i < 0) throw new ArgumentException($"{roomId} has no enemy, so no lead time.");
            return Mathf.Round((FIRST_LEAD - LEAD_STEP * i) * 100f) / 100f;
        }

        /// <summary>The room whose empty cells hold (x, y). Throws when there is none.</summary>
        public static Area1Room RoomAt(int x, int y)
        {
            foreach (Area1Room r in ROOMS)
                if (r.ContainsCell(x, y)) return r;
            throw new ArgumentException($"No room holds the cell ({x}, {y}).");
        }

        /// <summary>The patrol of the Saber or Spearman at this marker, as world x (cell centres). Throws when missing.</summary>
        public static Vector2 PatrolOf(Area1Marker enemy)
        {
            foreach (Area1Patrol p in PATROLS)
                if (p.Letter == enemy.Letter && p.Column == enemy.Column) return new Vector2(p.From + 0.5f, p.To + 0.5f);
            throw new ArgumentException($"No patrol for '{enemy.Letter}' at column {enemy.Column}.");
        }
    }

    /// <summary>What goes around one run of spikes: where a fall sends the Disciple back, and the coyote help zone.</summary>
    public readonly struct Area1SpikeSite
    {
        private const int MAX_BANK = 3;        // how far from the edge the bank is looked at, tiles
        private const float ASSIST_SIDE = 2f;  // past each end of the run, u
        private const float ASSIST_ABOVE = 1f; // above the higher bank, u

        /// <summary>The spikes.</summary>
        public readonly Area1Run Run;
        /// <summary>SafeGround points (feet): the banks that can be stood on.</summary>
        public readonly Vector2[] SafePoints;
        /// <summary>The HazardAssistZone.</summary>
        public readonly Rect Assist;

        private Area1SpikeSite(Area1Run run, Vector2[] safe, Rect assist)
        {
            Run = run;
            SafePoints = safe;
            Assist = assist;
        }

        /// <summary>
        /// The site of <paramref name="run"/>: on each side the first place to stand above its end (in the middle of its first
        /// 3 tiles; a narrow column: its middle), unless <see cref="Area1Data.RIGHT_SAFE_GROUND"/> says otherwise. A side
        /// with nothing to stand on in the room (a wall) has none.
        /// </summary>
        public static Area1SpikeSite Of(Area1Map map, Area1Run run)
        {
            Area1Room room = Area1Data.RoomAt(run.XMin, run.Y);
            var safe = new List<Vector2>();
            if (TryBank(map, room, run.XMin - 1, run.Y, -1, out Vector2 left)) safe.Add(left);
            if (Area1Data.RIGHT_SAFE_GROUND.TryGetValue(run.XMin, out Vector2 right)) safe.Add(right);
            else if (TryBank(map, room, run.XMax + 1, run.Y, 1, out right)) safe.Add(right);
            float top = run.Y + 1f;
            foreach (Vector2 p in safe) top = Mathf.Max(top, p.y);
            return new Area1SpikeSite(run, safe.ToArray(), Rect.MinMaxRect(run.XMin - ASSIST_SIDE, run.Y,
                run.XMax + 1 + ASSIST_SIDE, top + ASSIST_ABOVE));
        }

        private static bool TryBank(Area1Map map, Area1Room room, int x, int fromY, int away, out Vector2 point)
        {
            point = default;
            for (int y = fromY; y <= room.YMax; y++)
            {
                if (!room.ContainsCell(x, y)) return false;
                if (!map.CanStand(x, y) || !map.IsGround(x, y - 1)) continue;
                int width = 1;
                while (width < MAX_BANK && map.CanStand(x + away * width, y)) width++;
                float edge = away < 0 ? x + 1 : x;
                point = new Vector2(edge + away * width * 0.5f, y);
                return true;
            }
            return false;
        }
    }
}
