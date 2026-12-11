using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Sightless.EditorTools
{
    /// <summary>
    /// The autotile layout and rules shared by the greybox (ART-04) and courtyard (ART-06) Rule Tiles. Both sheets start
    /// with the same 4 × 4 cells of 32 px (row-major from the top-left): edges, outer and inner corners, fill and the
    /// one-way plank. The rule order matches SOLID_RULES in tools/art/draw_greybox_tiles.py.
    /// </summary>
    internal static class AutotileRules
    {
        // Sheet cells (row-major from the top-left).
        internal const int OUTER_TL = 0, TOP = 1, OUTER_TR = 2, INNER_NW = 3;
        internal const int LEFT = 4, FILL = 5, RIGHT = 6, INNER_NE = 7;
        internal const int OUTER_BL = 8, BOTTOM = 9, OUTER_BR = 10, INNER_SW = 11;
        internal const int PLANK_L = 12, PLANK_M = 13, PLANK_R = 14, INNER_SE = 15;
        /// <summary>Cells of the shared 4 × 4 block.</summary>
        internal const int BLOCK_CELLS = 16;

        private const int ANY = 0;
        private const int THIS = RuleTile.TilingRuleOutput.Neighbor.This;
        private const int NOT_THIS = RuleTile.TilingRuleOutput.Neighbor.NotThis;

        // Neighbour slots in RuleTile.TilingRule's default m_NeighborPositions order.
        internal enum N { NW, N, NE, W, E, SW, S, SE }

        /// <summary>(cell, conditions); first match wins, fallback is FILL.</summary>
        internal static readonly (int cell, (N dir, int value)[] when)[] SOLID_RULES =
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

        /// <summary>One-way plank: left end, right end, fallback middle.</summary>
        internal static readonly (int cell, (N dir, int value)[] when)[] ONE_WAY_RULES =
        {
            (PLANK_L, new[] { (N.W, NOT_THIS) }),
            (PLANK_R, new[] { (N.E, NOT_THIS) }),
        };

        /// <summary>
        /// The sheet's sprites by cell index (sprite names end in <c>_&lt;index&gt;</c>, see PixelArtImportPostprocessor).
        /// Throws when one of <paramref name="required"/> is missing.
        /// </summary>
        internal static Sprite[] LoadCells(string sheetPath, int count, IEnumerable<int> required)
        {
            var byIndex = new Sprite[count];
            foreach (Sprite s in AssetDatabase.LoadAllAssetsAtPath(sheetPath).OfType<Sprite>())
            {
                int us = s.name.LastIndexOf('_');
                if (us >= 0 && int.TryParse(s.name.Substring(us + 1), out int i) && i >= 0 && i < count) byIndex[i] = s;
            }
            int[] missing = required.Where(i => byIndex[i] == null).ToArray();
            if (missing.Length > 0)
                throw new InvalidOperationException(
                    $"{sheetPath} has no sprite for cell(s) {string.Join(", ", missing)}; check its import (32 px cells) and reimport.");
            return byIndex;
        }

        /// <summary>
        /// Creates (as <typeparamref name="T"/>) or updates in place the Rule Tile at <paramref name="path"/>: one tiling
        /// rule per entry of <paramref name="rules"/>, with the sprites <paramref name="spritesFor"/> gives for its cell
        /// (more than one → output Random, picked by Perlin noise of the cell position at <paramref name="perlinScale"/>,
        /// so the same cell always gets the same sprite).
        /// </summary>
        internal static T Write<T>(string path, Sprite defaultSprite, Tile.ColliderType collider,
            (int cell, (N dir, int value)[] when)[] rules, Func<int, Sprite[]> spritesFor, float perlinScale = 0.5f)
            where T : RuleTile
        {
            var tile = AssetDatabase.LoadAssetAtPath<T>(path);
            bool isNew = tile == null;
            if (isNew)
            {
                if (AssetDatabase.LoadMainAssetAtPath(path) != null)
                    throw new InvalidOperationException($"{path} exists but is not a {typeof(T).Name}; delete it and build again.");
                tile = ScriptableObject.CreateInstance<T>();
            }

            tile.m_DefaultSprite = defaultSprite;
            tile.m_DefaultGameObject = null;
            tile.m_DefaultColliderType = collider;
            tile.m_TilingRules = new List<RuleTile.TilingRule>();
            for (int r = 0; r < rules.Length; r++)
            {
                var neighbors = new List<int> { ANY, ANY, ANY, ANY, ANY, ANY, ANY, ANY };
                foreach ((N dir, int value) in rules[r].when) neighbors[(int)dir] = value;
                Sprite[] sprites = spritesFor(rules[r].cell);
                tile.m_TilingRules.Add(new RuleTile.TilingRule
                {
                    m_Id = r,
                    m_Sprites = sprites,
                    m_Output = sprites.Length > 1
                        ? RuleTile.TilingRuleOutput.OutputSprite.Random
                        : RuleTile.TilingRuleOutput.OutputSprite.Single,
                    m_PerlinScale = perlinScale,
                    m_ColliderType = collider,
                    m_RuleTransform = RuleTile.TilingRuleOutput.Transform.Fixed,
                    m_RandomTransform = RuleTile.TilingRuleOutput.Transform.Fixed,
                    m_Neighbors = neighbors,
                });
            }

            if (isNew) AssetDatabase.CreateAsset(tile, path);
            else EditorUtility.SetDirty(tile);
            return tile;
        }
    }
}
