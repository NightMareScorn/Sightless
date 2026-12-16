using System.Collections.Generic;
using UnityEngine;

namespace Sightless.EditorTools.Area1
{
    /// <summary>A piece of rope (ART-06 props).</summary>
    public enum Area1RopePiece
    {
        /// <summary>Top end, under what it hangs from.</summary>
        Hook,
        /// <summary>Rope through the whole cell.</summary>
        Rope,
        /// <summary>Bottom end, tied around the beam.</summary>
        Knot,
    }

    /// <summary>
    /// Where ropes hang (LD-02, plan Q7): a beam with no column under it hangs by its two end cells, from the stone or the
    /// first beam straight above, and never runs on through it. An end set in a wall needs none. An end with nothing over it
    /// in its own room (a hole in the ceiling), or only farther than <see cref="MAX_LENGTH"/>, gets none.
    /// </summary>
    public static class Area1Ropes
    {
        /// <summary>Longest rope, cells.</summary>
        public const int MAX_LENGTH = 18;

        /// <summary>Every rope cell of the map, for the Decor layer.</summary>
        public static Dictionary<Vector2Int, Area1RopePiece> Plan(Area1Map map)
        {
            var cells = new Dictionary<Vector2Int, Area1RopePiece>();
            foreach (Area1Run beam in Area1Map.Runs(map.OneWay))
            {
                if (HasColumn(map, beam)) continue;
                if (!map.IsGround(beam.XMin - 1, beam.Y)) Hang(map, cells, new Vector2Int(beam.XMin, beam.Y));
                if (!map.IsGround(beam.XMax + 1, beam.Y)) Hang(map, cells, new Vector2Int(beam.XMax, beam.Y));
            }
            return cells;
        }

        private static bool HasColumn(Area1Map map, Area1Run beam)
        {
            for (int x = beam.XMin; x <= beam.XMax; x++)
                if (map.Columns.Contains(new Vector2Int(x, beam.Y - 1))) return true;
            return false;
        }

        private static void Hang(Area1Map map, Dictionary<Vector2Int, Area1RopePiece> cells, Vector2Int end)
        {
            int ceiling = Area1Data.RoomAt(end.x, end.y).YMax + 1; // the slab over the room: a beam may lie in it
            int top = end.y + 1; // becomes the cell of the hook
            while (top - end.y <= MAX_LENGTH)
            {
                if (map.OneWay.Contains(new Vector2Int(end.x, top))) break; // hooked on the beam itself
                if (map.IsGround(end.x, top + 1)) break;                    // hooked under the stone
                top++;
            }
            if (top - end.y > MAX_LENGTH || top > ceiling || map.IsGround(end.x, top)) return;
            Put(cells, end, Area1RopePiece.Knot);
            for (int y = end.y + 1; y < top; y++) Put(cells, new Vector2Int(end.x, y), Area1RopePiece.Rope);
            Put(cells, new Vector2Int(end.x, top), Area1RopePiece.Hook);
        }

        /// <summary>
        /// A knot and a hook in one cell (a beam hanging under the end of another): the hook shows, so the lower rope starts at
        /// the beam and the upper one ends there.
        /// </summary>
        private static void Put(Dictionary<Vector2Int, Area1RopePiece> cells, Vector2Int cell, Area1RopePiece piece)
        {
            if (piece == Area1RopePiece.Knot && cells.TryGetValue(cell, out Area1RopePiece old) && old == Area1RopePiece.Hook) return;
            cells[cell] = piece;
        }
    }
}
