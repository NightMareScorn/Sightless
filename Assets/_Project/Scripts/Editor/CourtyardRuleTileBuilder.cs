using System;
using System.Linq;
using Sightless.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Sightless.EditorTools
{
    /// <summary>
    /// ART-06: builds the sect courtyard tiles (Prologue and Area 1) in <c>Art/Tiles/Courtyard/</c> from two hand-drawn
    /// sheets of 32 px cells.
    /// <list type="bullet">
    /// <item><c>tile_courtyard_autotile.png</c> (4 × 5): the first 4 rows in the greybox order (<see cref="AutotileRules"/>),
    /// row 5 ASH_TL, ASH_TOP_A, ASH_TR, ASH_TOP_B.</item>
    /// <item><c>tile_courtyard_props.png</c> (4 × 2, column 4 empty): COLUMN_HEAD, COLUMN_SHAFT, COLUMN_FOOT /
    /// ROPE_HOOK, ROPE, ROPE_KNOT.</item>
    /// </list>
    /// Output: <c>tile_courtyard_solid</c> (Grid collider) and <c>tile_courtyard_ash_solid</c> (the top row ash-covered, the
    /// top picked between ASH_TOP_A and ASH_TOP_B by cell position), both <see cref="SiblingRuleTile"/> of the group
    /// <see cref="STONE_GROUP"/> so ash and clean stone join as one block; <c>tile_courtyard_oneway</c> (Sprite collider, top
    /// 8 px); six plain Tiles without collider for the props. Same rules as the greybox tiles; existing assets are updated in
    /// place. Menu: Sightless → Build Courtyard Rule Tiles.
    /// </summary>
    public static class CourtyardRuleTileBuilder
    {
        /// <summary>Folder of the courtyard sheets and tiles.</summary>
        public const string DIR = "Assets/_Project/Art/Tiles/Courtyard";
        /// <summary>Solid stone (Ground).</summary>
        public const string SOLID_PATH = DIR + "/tile_courtyard_solid.asset";
        /// <summary>One-way roof beam (OneWay).</summary>
        public const string ONE_WAY_PATH = DIR + "/tile_courtyard_oneway.asset";
        /// <summary>Solid stone with an ash-covered top (Area 1).</summary>
        public const string ASH_SOLID_PATH = DIR + "/tile_courtyard_ash_solid.asset";
        /// <summary>Sibling group of the solid and ash-solid tiles.</summary>
        public const string STONE_GROUP = "courtyard_stone";
        /// <summary>Props tiles (Decor layer), by name.</summary>
        public const string COLUMN_HEAD_PATH = DIR + "/tile_courtyard_column_head.asset";
        /// <summary>Column shaft.</summary>
        public const string COLUMN_SHAFT_PATH = DIR + "/tile_courtyard_column_shaft.asset";
        /// <summary>Column foot (stands on the ground).</summary>
        public const string COLUMN_FOOT_PATH = DIR + "/tile_courtyard_column_foot.asset";
        /// <summary>Rope hook (under a stone block).</summary>
        public const string ROPE_HOOK_PATH = DIR + "/tile_courtyard_rope_hook.asset";
        /// <summary>Rope.</summary>
        public const string ROPE_PATH = DIR + "/tile_courtyard_rope.asset";
        /// <summary>Rope knot (on the beam end).</summary>
        public const string ROPE_KNOT_PATH = DIR + "/tile_courtyard_rope_knot.asset";

        private const string SHEET_PATH = DIR + "/tile_courtyard_autotile.png";
        private const string PROPS_PATH = DIR + "/tile_courtyard_props.png";

        // Row 5 of the autotile sheet.
        private const int ASH_TL = 16, ASH_TOP_A = 17, ASH_TR = 18, ASH_TOP_B = 19;
        private const int SHEET_CELLS = 20;
        // Props sheet (cells 3 and 7 are empty and have no sprite).
        private const int COLUMN_HEAD = 0, COLUMN_SHAFT = 1, COLUMN_FOOT = 2, ROPE_HOOK = 4, ROPE = 5, ROPE_KNOT = 6;
        private const int PROPS_CELLS = 8;

        // Perlin scale of the ash top pick: not a multiple of 0.5, so whole cells do not all land on the noise lattice.
        private const float ASH_PERLIN_SCALE = 0.73f;

        /// <summary>Creates or updates every courtyard tile.</summary>
        [MenuItem("Sightless/Build Courtyard Rule Tiles")]
        public static void Build()
        {
            Sprite[] cells = AutotileRules.LoadCells(SHEET_PATH, SHEET_CELLS, Enumerable.Range(0, SHEET_CELLS));
            Sprite[] One(int cell) => new[] { cells[cell] };
            Sprite[] Ash(int cell) => cell switch
            {
                AutotileRules.OUTER_TL => new[] { cells[ASH_TL] },
                AutotileRules.OUTER_TR => new[] { cells[ASH_TR] },
                AutotileRules.TOP => new[] { cells[ASH_TOP_A], cells[ASH_TOP_B] },
                _ => new[] { cells[cell] },
            };

            var solid = AutotileRules.Write<SiblingRuleTile>(SOLID_PATH, cells[AutotileRules.FILL], Tile.ColliderType.Grid,
                AutotileRules.SOLID_RULES, One);
            solid.siblingGroup = STONE_GROUP;
            var ash = AutotileRules.Write<SiblingRuleTile>(ASH_SOLID_PATH, cells[AutotileRules.FILL], Tile.ColliderType.Grid,
                AutotileRules.SOLID_RULES, Ash, ASH_PERLIN_SCALE);
            ash.siblingGroup = STONE_GROUP;
            EditorUtility.SetDirty(solid);
            EditorUtility.SetDirty(ash);
            AutotileRules.Write<RuleTile>(ONE_WAY_PATH, cells[AutotileRules.PLANK_M], Tile.ColliderType.Sprite,
                AutotileRules.ONE_WAY_RULES, One);

            Sprite[] props = AutotileRules.LoadCells(PROPS_PATH, PROPS_CELLS,
                new[] { COLUMN_HEAD, COLUMN_SHAFT, COLUMN_FOOT, ROPE_HOOK, ROPE, ROPE_KNOT });
            WriteProp(COLUMN_HEAD_PATH, props[COLUMN_HEAD]);
            WriteProp(COLUMN_SHAFT_PATH, props[COLUMN_SHAFT]);
            WriteProp(COLUMN_FOOT_PATH, props[COLUMN_FOOT]);
            WriteProp(ROPE_HOOK_PATH, props[ROPE_HOOK]);
            WriteProp(ROPE_PATH, props[ROPE]);
            WriteProp(ROPE_KNOT_PATH, props[ROPE_KNOT]);

            AssetDatabase.SaveAssets();
            Debug.Log($"[CourtyardRuleTileBuilder] built the courtyard tiles in {DIR}");
        }

        /// <summary>Batchmode entry: <c>-executeMethod Sightless.EditorTools.CourtyardRuleTileBuilder.BuildFromCommandLine</c>.</summary>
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

        /// <summary>A plain Tile without collider (scenery that never blocks).</summary>
        private static void WriteProp(string path, Sprite sprite)
        {
            var tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
            bool isNew = tile == null;
            if (isNew) tile = ScriptableObject.CreateInstance<Tile>();
            tile.sprite = sprite;
            tile.color = Color.white;
            tile.colliderType = Tile.ColliderType.None;
            tile.flags = TileFlags.LockColor;
            if (isNew) AssetDatabase.CreateAsset(tile, path);
            else EditorUtility.SetDirty(tile);
        }
    }
}
