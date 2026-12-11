using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Sightless.EditorTools
{
    /// <summary>
    /// ART-04: builds two Rule Tiles from tile_greybox_autotile.png (exported by
    /// tools/art/draw_greybox_tiles.py, 4x4 cells of 32 px):
    /// <list type="bullet">
    /// <item><c>tile_greybox_solid.asset</c>: edges, outer and inner corners and fill; Grid collider.</item>
    /// <item><c>tile_greybox_oneway.asset</c>: one-way plank (left end / middle / right end) for a
    /// separate tilemap with a PlatformEffector2D (DEV-03); Sprite collider (top 8 px).</item>
    /// </list>
    /// The rules are <see cref="AutotileRules"/> (shared with the ART-06 courtyard tiles); the Python script's preview
    /// production/qa/evidence/art-04-greybox-room.png shows the expected result.
    /// Existing assets are updated in place. Menu: Sightless → Build Greybox Rule Tiles.
    /// </summary>
    public static class GreyboxRuleTileBuilder
    {
        private const string SHEET_PATH = "Assets/_Project/Art/Tiles/tile_greybox_autotile.png";
        private const string SOLID_PATH = "Assets/_Project/Art/Tiles/tile_greybox_solid.asset";
        private const string ONE_WAY_PATH = "Assets/_Project/Art/Tiles/tile_greybox_oneway.asset";

        /// <summary>Creates or updates both Rule Tiles.</summary>
        [MenuItem("Sightless/Build Greybox Rule Tiles")]
        public static void Build()
        {
            Sprite[] cells = AutotileRules.LoadCells(SHEET_PATH, AutotileRules.BLOCK_CELLS,
                Enumerable.Range(0, AutotileRules.BLOCK_CELLS));
            Sprite[] One(int cell) => new[] { cells[cell] };
            AutotileRules.Write<RuleTile>(SOLID_PATH, cells[AutotileRules.FILL], Tile.ColliderType.Grid,
                AutotileRules.SOLID_RULES, One);
            AutotileRules.Write<RuleTile>(ONE_WAY_PATH, cells[AutotileRules.PLANK_M], Tile.ColliderType.Sprite,
                AutotileRules.ONE_WAY_RULES, One);
            AssetDatabase.SaveAssets();
            Debug.Log($"[GreyboxRuleTileBuilder] built {SOLID_PATH} and {ONE_WAY_PATH}");
        }

        /// <summary>Batchmode entry: <c>-executeMethod Sightless.EditorTools.GreyboxRuleTileBuilder.BuildFromCommandLine</c>.</summary>
        public static void BuildFromCommandLine()
        {
            try
            {
                Build();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }
    }
}
