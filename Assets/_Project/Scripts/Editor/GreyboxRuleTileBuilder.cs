using System;
using System.Collections.Generic;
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
    /// The rule order matches SOLID_RULES in the Python script, whose preview
    /// production/qa/evidence/art-04-greybox-room.png shows the expected result.
    /// Existing assets are updated in place. Menu: Sightless → Build Greybox Rule Tiles.
    /// </summary>
    public static class GreyboxRuleTileBuilder
    {
        private const string SHEET_PATH = "Assets/_Project/Art/Tiles/tile_greybox_autotile.png";
        private const string SOLID_PATH = "Assets/_Project/Art/Tiles/tile_greybox_solid.asset";
        private const string ONE_WAY_PATH = "Assets/_Project/Art/Tiles/tile_greybox_oneway.asset";

        // Sheet cells (row-major from the top-left).
        private const int OUTER_TL = 0, TOP = 1, OUTER_TR = 2, INNER_NW = 3;
        private const int LEFT = 4, FILL = 5, RIGHT = 6, INNER_NE = 7;
        private const int OUTER_BL = 8, BOTTOM = 9, OUTER_BR = 10, INNER_SW = 11;
        private const int PLANK_L = 12, PLANK_M = 13, PLANK_R = 14, INNER_SE = 15;

        private const int ANY = 0;
        private const int THIS = RuleTile.TilingRuleOutput.Neighbor.This;
        private const int NOT_THIS = RuleTile.TilingRuleOutput.Neighbor.NotThis;

        // Neighbour slots in RuleTile.TilingRule's default m_NeighborPositions order.
        private enum N { NW, N, NE, W, E, SW, S, SE }

        /// <summary>(cell, conditions); first match wins, fallback is FILL.</summary>
        private static readonly (int cell, (N dir, int value)[] when)[] SOLID_RULES =
        {
            (OUTER_TL, new[] { (N.N, NOT_THIS), (N.W, NOT_THIS) }),
            (OUTER_TR, new[] { (N.N, NOT_THIS), (N.E, NOT_THIS) }),
            (TOP, new[] { (N.N, NOT_THIS) }),
            (OUTER_BL, new[] { (N.S, NOT_THIS), (N.W, NOT_THIS) }),
            (OUTER_BR, new[] { (N.S, NOT_THIS), (N.E, NOT_THIS) }),
            (BOTTOM, new[] { (N.S, NOT_THIS) }),
            (LEFT, new[] { (N.W, NOT_THIS) }),
            (RIGHT, new[] { (N.E, NOT_THIS) }),
            (INNER_NW, new[] { (N.NW, NOT_THIS) }),
            (INNER_NE, new[] { (N.NE, NOT_THIS) }),
            (INNER_SW, new[] { (N.SW, NOT_THIS) }),
            (INNER_SE, new[] { (N.SE, NOT_THIS) }),
        };

        private static readonly (int cell, (N dir, int value)[] when)[] ONE_WAY_RULES =
        {
            (PLANK_L, new[] { (N.W, NOT_THIS) }),
            (PLANK_R, new[] { (N.E, NOT_THIS) }),
        };

        /// <summary>Creates or updates both Rule Tiles.</summary>
        [MenuItem("Sightless/Build Greybox Rule Tiles")]
        public static void Build()
        {
            Sprite[] cells = LoadCells();
            Write(SOLID_PATH, cells[FILL], Tile.ColliderType.Grid, SOLID_RULES, cells);
            Write(ONE_WAY_PATH, cells[PLANK_M], Tile.ColliderType.Sprite, ONE_WAY_RULES, cells);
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

        private static Sprite[] LoadCells()
        {
            var byIndex = new Sprite[16];
            foreach (Sprite s in AssetDatabase.LoadAllAssetsAtPath(SHEET_PATH).OfType<Sprite>())
            {
                int us = s.name.LastIndexOf('_');
                if (us >= 0 && int.TryParse(s.name.Substring(us + 1), out int i) && i >= 0 && i < 16) byIndex[i] = s;
            }
            if (byIndex.Any(s => s == null))
                throw new InvalidOperationException($"{SHEET_PATH} is not sliced into 16 sprites; run tools/art/draw_greybox_tiles.py and reimport.");
            return byIndex;
        }

        private static void Write(string path, Sprite defaultSprite, Tile.ColliderType collider,
            (int cell, (N dir, int value)[] when)[] rules, Sprite[] cells)
        {
            var tile = AssetDatabase.LoadAssetAtPath<RuleTile>(path);
            bool isNew = tile == null;
            if (isNew) tile = ScriptableObject.CreateInstance<RuleTile>();

            tile.m_DefaultSprite = defaultSprite;
            tile.m_DefaultGameObject = null;
            tile.m_DefaultColliderType = collider;
            tile.m_TilingRules = new List<RuleTile.TilingRule>();
            for (int r = 0; r < rules.Length; r++)
            {
                var neighbors = new List<int> { ANY, ANY, ANY, ANY, ANY, ANY, ANY, ANY };
                foreach ((N dir, int value) in rules[r].when) neighbors[(int)dir] = value;
                tile.m_TilingRules.Add(new RuleTile.TilingRule
                {
                    m_Id = r,
                    m_Sprites = new[] { cells[rules[r].cell] },
                    m_Output = RuleTile.TilingRuleOutput.OutputSprite.Single,
                    m_ColliderType = collider,
                    m_RuleTransform = RuleTile.TilingRuleOutput.Transform.Fixed,
                    m_Neighbors = neighbors,
                });
            }

            if (isNew) AssetDatabase.CreateAsset(tile, path);
            else EditorUtility.SetDirty(tile);
        }
    }
}
