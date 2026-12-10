using System.Linq;
using NUnit.Framework;
using Sightless.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Sightless.Tests.World
{
    /// <summary>
    /// ART-06: the courtyard tiles built from tile_courtyard_autotile.png and tile_courtyard_props.png. The three Rule Tiles
    /// exist with every rule's sprite from the courtyard sheet and the right collider; the ash solid uses the ash cells for
    /// its top row (both ash tops); the solid and ash solid are one sibling group (each is <c>This</c> to the other) while the
    /// one-way beam and the greybox tile are not; on a real tilemap an ash run beside a clean run joins with no edge; the six
    /// props tiles have no collider; the empty props cells have no sprite.
    /// </summary>
    public class CourtyardTileTests
    {
        private const string DIR = "Assets/_Project/Art/Tiles/Courtyard";
        private const string AUTOTILE = DIR + "/tile_courtyard_autotile.png";
        private const string PROPS = DIR + "/tile_courtyard_props.png";
        private const string SOLID = DIR + "/tile_courtyard_solid.asset";
        private const string ONE_WAY = DIR + "/tile_courtyard_oneway.asset";
        private const string ASH = DIR + "/tile_courtyard_ash_solid.asset";
        private const string GREYBOX_SOLID = "Assets/_Project/Art/Tiles/tile_greybox_solid.asset";
        private static readonly string[] PROP_NAMES =
            { "column_head", "column_shaft", "column_foot", "rope_hook", "rope", "rope_knot" };

        // Sheet cells: 0..15 as the greybox sheet, then ASH_TL 16, ASH_TOP_A 17, ASH_TR 18, ASH_TOP_B 19.
        private const int OUTER_TL = 0, TOP = 1, OUTER_TR = 2, FILL = 5, PLANK_M = 13;
        private const int ASH_TL = 16, ASH_TOP_A = 17, ASH_TR = 18, ASH_TOP_B = 19;
        private const int RULE_OUTER_TL = 0, RULE_OUTER_TR = 1, RULE_TOP = 2; // first three solid rules
        private const int SOLID_RULE_COUNT = 12;
        private const int ONE_WAY_RULE_COUNT = 2;

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.IsNotNull(asset, path);
            return asset;
        }

        private static Sprite Cell(string sheet, int index) =>
            AssetDatabase.LoadAllAssetsAtPath(sheet).OfType<Sprite>()
                .FirstOrDefault(s => s.name == $"{System.IO.Path.GetFileNameWithoutExtension(sheet)}_{index}");

        private static void AssertAllSpritesFromCourtyard(RuleTile tile)
        {
            string sheet = AssetDatabase.GetAssetPath(tile.m_DefaultSprite);
            Assert.AreEqual(AUTOTILE, sheet, $"{tile.name} default sprite");
            foreach (RuleTile.TilingRule rule in tile.m_TilingRules)
            {
                Assert.IsNotEmpty(rule.m_Sprites, $"{tile.name} rule {rule.m_Id}");
                foreach (Sprite s in rule.m_Sprites)
                {
                    Assert.IsNotNull(s, $"{tile.name} rule {rule.m_Id}");
                    Assert.AreEqual(AUTOTILE, AssetDatabase.GetAssetPath(s), $"{tile.name} rule {rule.m_Id}");
                }
            }
        }

        [Test]
        public void Sheets_SlicedInto32PxCells_EmptyPropsCellsHaveNoSprite()
        {
            Assert.AreEqual(20, AssetDatabase.LoadAllAssetsAtPath(AUTOTILE).OfType<Sprite>().Count());
            Sprite[] props = AssetDatabase.LoadAllAssetsAtPath(PROPS).OfType<Sprite>().ToArray();
            Assert.AreEqual(6, props.Length);
            Assert.IsNull(Cell(PROPS, 3));
            Assert.IsNull(Cell(PROPS, 7));
            foreach (Sprite s in props)
            {
                Assert.AreEqual(32f, s.rect.width, s.name);
                Assert.AreEqual(32f, s.pixelsPerUnit, s.name);
            }
        }

        [Test]
        public void Solid_SameRulesAsGreybox_GridCollider_StoneGroup()
        {
            var tile = Load<SiblingRuleTile>(SOLID);
            var greybox = Load<RuleTile>(GREYBOX_SOLID);

            Assert.AreEqual(SOLID_RULE_COUNT, tile.m_TilingRules.Count);
            Assert.AreEqual(Tile.ColliderType.Grid, tile.m_DefaultColliderType);
            Assert.IsTrue(tile.m_TilingRules.All(r => r.m_ColliderType == Tile.ColliderType.Grid));
            Assert.AreSame(Cell(AUTOTILE, FILL), tile.m_DefaultSprite);
            AssertAllSpritesFromCourtyard(tile);
            for (int i = 0; i < SOLID_RULE_COUNT; i++)
            {
                CollectionAssert.AreEqual(greybox.m_TilingRules[i].m_Neighbors, tile.m_TilingRules[i].m_Neighbors, $"rule {i}");
                string greyName = greybox.m_TilingRules[i].m_Sprites[0].name.Replace("tile_greybox_autotile", "");
                string name = tile.m_TilingRules[i].m_Sprites[0].name.Replace("tile_courtyard_autotile", "");
                Assert.AreEqual(greyName, name, $"rule {i}: same cell");
            }
            Assert.IsNotEmpty(tile.siblingGroup);
        }

        [Test]
        public void OneWay_PlankRules_SpriteCollider()
        {
            var tile = Load<RuleTile>(ONE_WAY);

            Assert.AreEqual(ONE_WAY_RULE_COUNT, tile.m_TilingRules.Count);
            Assert.AreEqual(Tile.ColliderType.Sprite, tile.m_DefaultColliderType);
            Assert.IsTrue(tile.m_TilingRules.All(r => r.m_ColliderType == Tile.ColliderType.Sprite));
            Assert.AreSame(Cell(AUTOTILE, PLANK_M), tile.m_DefaultSprite);
            AssertAllSpritesFromCourtyard(tile);
            Assert.IsFalse(tile is SiblingRuleTile s && !string.IsNullOrEmpty(s.siblingGroup), "the beam is not stone");
        }

        [Test]
        public void AshSolid_AshCellsOnTheTopRow_RandomTop_RestCleanStone()
        {
            var ash = Load<SiblingRuleTile>(ASH);
            var solid = Load<SiblingRuleTile>(SOLID);

            Assert.AreEqual(SOLID_RULE_COUNT, ash.m_TilingRules.Count);
            Assert.AreEqual(Tile.ColliderType.Grid, ash.m_DefaultColliderType);
            AssertAllSpritesFromCourtyard(ash);
            CollectionAssert.AreEqual(new[] { Cell(AUTOTILE, ASH_TL) }, ash.m_TilingRules[RULE_OUTER_TL].m_Sprites);
            CollectionAssert.AreEqual(new[] { Cell(AUTOTILE, ASH_TR) }, ash.m_TilingRules[RULE_OUTER_TR].m_Sprites);
            CollectionAssert.AreEqual(new[] { Cell(AUTOTILE, ASH_TOP_A), Cell(AUTOTILE, ASH_TOP_B) },
                ash.m_TilingRules[RULE_TOP].m_Sprites);
            Assert.AreEqual(RuleTile.TilingRuleOutput.OutputSprite.Random, ash.m_TilingRules[RULE_TOP].m_Output);
            Assert.AreSame(Cell(AUTOTILE, OUTER_TL), solid.m_TilingRules[RULE_OUTER_TL].m_Sprites[0]);
            Assert.AreSame(Cell(AUTOTILE, TOP), solid.m_TilingRules[RULE_TOP].m_Sprites[0]);
            Assert.AreSame(Cell(AUTOTILE, OUTER_TR), solid.m_TilingRules[RULE_OUTER_TR].m_Sprites[0]);
            for (int i = 3; i < SOLID_RULE_COUNT; i++)
                Assert.AreSame(solid.m_TilingRules[i].m_Sprites[0], ash.m_TilingRules[i].m_Sprites[0], $"rule {i} clean stone");
        }

        [Test]
        public void SiblingRule_AshAndSolidAreThisToEachOther_BeamAndGreyboxAreNot()
        {
            var ash = Load<SiblingRuleTile>(ASH);
            var solid = Load<SiblingRuleTile>(SOLID);
            var oneWay = Load<RuleTile>(ONE_WAY);
            var greybox = Load<RuleTile>(GREYBOX_SOLID);
            const int THIS = RuleTile.TilingRuleOutput.Neighbor.This;
            const int NOT_THIS = RuleTile.TilingRuleOutput.Neighbor.NotThis;

            Assert.AreEqual(solid.siblingGroup, ash.siblingGroup);
            Assert.IsTrue(ash.RuleMatch(THIS, solid));
            Assert.IsFalse(ash.RuleMatch(NOT_THIS, solid));
            Assert.IsTrue(solid.RuleMatch(THIS, ash));
            Assert.IsTrue(ash.RuleMatch(THIS, ash));
            foreach (TileBase other in new TileBase[] { oneWay, greybox, null })
            {
                Assert.IsFalse(ash.RuleMatch(THIS, other), other != null ? other.name : "empty");
                Assert.IsTrue(ash.RuleMatch(NOT_THIS, other), other != null ? other.name : "empty");
            }
        }

        [Test]
        public void Tilemap_AshBesideCleanStone_JoinsWithoutAnEdge_AshTopsMix()
        {
            var ash = Load<SiblingRuleTile>(ASH);
            var solid = Load<SiblingRuleTile>(SOLID);
            var go = new GameObject("Courtyard test grid", typeof(Grid));
            try
            {
                var mapGo = new GameObject("Tiles");
                mapGo.transform.SetParent(go.transform, false);
                var map = mapGo.AddComponent<Tilemap>();
                // Two rows: x 0..11 ash, x 12..19 clean stone.
                for (int x = 0; x < 20; x++)
                for (int y = 0; y < 2; y++)
                    map.SetTile(new Vector3Int(x, y, 0), x < 12 ? ash : solid);
                map.RefreshAllTiles();

                Assert.AreSame(Cell(AUTOTILE, ASH_TL), map.GetSprite(new Vector3Int(0, 1, 0)));
                Assert.AreSame(Cell(AUTOTILE, OUTER_TR), map.GetSprite(new Vector3Int(19, 1, 0)));
                Sprite[] ashTops = { Cell(AUTOTILE, ASH_TOP_A), Cell(AUTOTILE, ASH_TOP_B) };
                for (int x = 1; x < 12; x++)
                    CollectionAssert.Contains(ashTops, map.GetSprite(new Vector3Int(x, 1, 0)), $"x {x} ash top");
                for (int x = 12; x < 19; x++)
                    Assert.AreSame(Cell(AUTOTILE, TOP), map.GetSprite(new Vector3Int(x, 1, 0)), $"x {x} clean top");
                // Where they meet: plain bottom edges, no side edge on either tile.
                Assert.AreSame(Cell(AUTOTILE, 9), map.GetSprite(new Vector3Int(11, 0, 0)), "ash x 11 bottom, no right edge");
                Assert.AreSame(Cell(AUTOTILE, 9), map.GetSprite(new Vector3Int(12, 0, 0)), "stone x 12 bottom, no left edge");
                var tops = Enumerable.Range(1, 11).Select(x => map.GetSprite(new Vector3Int(x, 1, 0))).ToArray();
                Assert.IsTrue(tops.Contains(ashTops[0]) && tops.Contains(ashTops[1]), "both ash tops appear in a run of 11");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Props_SixPlainTilesWithoutCollider()
        {
            foreach (string name in PROP_NAMES)
            {
                var tile = Load<Tile>($"{DIR}/tile_courtyard_{name}.asset");
                Assert.AreEqual(Tile.ColliderType.None, tile.colliderType, name);
                Assert.IsNotNull(tile.sprite, name);
                Assert.AreEqual(PROPS, AssetDatabase.GetAssetPath(tile.sprite), name);
            }
        }
    }
}
