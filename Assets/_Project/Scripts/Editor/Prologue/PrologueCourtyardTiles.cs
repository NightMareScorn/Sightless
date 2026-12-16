using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Sightless.EditorTools.Prologue
{
    /// <summary>
    /// ART-06 in the hand-edited <c>Prologue.unity</c>, without building it again: <c>Tilemap.SwapTile</c> greybox solid →
    /// courtyard solid on Ground and greybox one-way → courtyard one-way on OneWay; removes the OneWay cells the map no
    /// longer has (the hall beam split in two, x 171–176 left open where the roof fell); adds the Decor tilemap if it is
    /// missing and paints the columns from the map (<see cref="PrologueBuilder.PaintColumns"/>). Running it again changes
    /// nothing more. Nothing else in the scene is touched. Menu: Sightless → Prologue → Use Courtyard Tiles.
    /// </summary>
    public static class PrologueCourtyardTiles
    {
        private const string GREYBOX_SOLID = "Assets/_Project/Art/Tiles/tile_greybox_solid.asset";
        private const string GREYBOX_ONE_WAY = "Assets/_Project/Art/Tiles/tile_greybox_oneway.asset";

        /// <summary>Opens the Prologue, swaps its tiles, adds the columns and saves it.</summary>
        [MenuItem("Sightless/Prologue/Use Courtyard Tiles")]
        public static void ApplyFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Apply();
        }

        /// <summary>
        /// Batchmode entry:
        /// <c>-executeMethod Sightless.EditorTools.Prologue.PrologueCourtyardTiles.ApplyFromCommandLine</c>.
        /// </summary>
        public static void ApplyFromCommandLine()
        {
            try
            {
                Apply();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>Does the change and saves the scene.</summary>
        public static void Apply()
        {
            PrologueMap map = PrologueMap.Load();
            var scene = EditorSceneManager.OpenScene(PrologueBuilder.SCENE_PATH, OpenSceneMode.Single);
            Grid grid = scene.GetRootGameObjects().Select(g => g.GetComponent<Grid>()).FirstOrDefault(g => g != null);
            if (grid == null) throw new InvalidOperationException("Prologue.unity has no Grid.");
            Tilemap ground = Child(grid, PrologueBuilder.GROUND);
            Tilemap oneWay = Child(grid, PrologueBuilder.ONE_WAY);

            ground.SwapTile(PrologueBuilder.Need<TileBase>(GREYBOX_SOLID),
                PrologueBuilder.Need<TileBase>(CourtyardRuleTileBuilder.SOLID_PATH));
            oneWay.SwapTile(PrologueBuilder.Need<TileBase>(GREYBOX_ONE_WAY),
                PrologueBuilder.Need<TileBase>(CourtyardRuleTileBuilder.ONE_WAY_PATH));

            var removed = new List<Vector3Int>();
            foreach (Vector3Int cell in oneWay.cellBounds.allPositionsWithin)
                if (oneWay.HasTile(cell) && !map.OneWay.Contains(new Vector2Int(cell.x, cell.y))) removed.Add(cell);
            foreach (Vector3Int cell in removed) oneWay.SetTile(cell, null);
            oneWay.CompressBounds();

            Tilemap decor = Find(grid, PrologueBuilder.DECOR);
            if (decor == null) decor = PrologueBuilder.Layer(grid.transform, PrologueBuilder.DECOR, PrologueBuilder.DECOR_SORTING);
            PrologueBuilder.PaintColumns(decor, map.Columns);

            ground.RefreshAllTiles();
            oneWay.RefreshAllTiles();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[PrologueCourtyardTiles] courtyard tiles in {PrologueBuilder.SCENE_PATH}; removed {removed.Count} beam cells, " +
                      $"{map.Columns.Count} column cells");
        }

        // Unity objects: compare with == null, not ?. or ?? (a missing component is a "fake null" in the Editor).
        private static Tilemap Find(Grid grid, string name)
        {
            Transform t = grid.transform.Find(name);
            if (t == null) return null;
            Tilemap map = t.GetComponent<Tilemap>();
            return map != null ? map : null;
        }

        private static Tilemap Child(Grid grid, string name)
        {
            Tilemap map = Find(grid, name);
            if (map == null) throw new InvalidOperationException($"Prologue.unity has no {name} tilemap under the Grid.");
            return map;
        }
    }
}
