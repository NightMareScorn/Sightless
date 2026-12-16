using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Sightless.CameraRig;
using Sightless.Combat;
using Sightless.Dialogue;
using Sightless.Enemies;
using Sightless.Player;
using Sightless.Prologue;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Sightless.Tests.Prologue
{
    /// <summary>
    /// LD-01 spec A, D, E: the committed Prologue scene is at index 1 of the build list after Bootstrap; it has the Ground and
    /// OneWay tilemaps (one-way through an effector); each of the 8 respawn points stands on floor; the 5 arenas' walls are
    /// off at start and their inner faces sit on the section edges; the enemies wait (held, lead 1.5 s), the bandits and The
    /// Sect Leader are hidden; there is no sandbox debug layer (F1 black, readout, sandbox keys, reach box). ART-06: Ground and
    /// OneWay use only the courtyard tiles (no greybox tile left); the Decor tilemap has no collider and draws over the tiles
    /// and under every character; the hall has two 5-tile beams, each with a column (head, shafts, foot on the ground) at its
    /// middle, x 140 and 151.
    /// </summary>
    public class PrologueSceneTests
    {
        private const string SCENE = "Assets/_Project/Scenes/Prologue.unity";
        private const string BOOTSTRAP = "Assets/_Project/Scenes/Bootstrap.unity";
        private const float LEAD = 1.5f;
        private const string COURTYARD = "Assets/_Project/Art/Tiles/Courtyard/";
        private const string GREYBOX_SOLID = "Assets/_Project/Art/Tiles/tile_greybox_solid.asset";
        private const string GREYBOX_ONE_WAY = "Assets/_Project/Art/Tiles/tile_greybox_oneway.asset";
        private const int BEAM_ROW = 5;
        private static readonly int[] COLUMN_X = { 140, 151 };
        private static readonly (int from, int to)[] BEAMS = { (138, 142), (149, 153) };
        private const int HALL_FROM = 132, HALL_TO = 162;
        private Scene _scene;

        [SetUp]
        public void SetUp() => _scene = EditorSceneManager.OpenScene(SCENE, OpenSceneMode.Single);

        [TearDown]
        public void TearDown() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        private T[] All<T>() where T : Component =>
            _scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();

        private T One<T>() where T : Component
        {
            T[] all = All<T>();
            Assert.AreEqual(1, all.Length, typeof(T).Name);
            return all[0];
        }

        private Tilemap Map(string name)
        {
            Tilemap map = All<Tilemap>().FirstOrDefault(t => t.name == name);
            Assert.IsNotNull(map, name);
            return map;
        }

        private static object Field(object target, string name) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);

        [Test]
        public void BuildList_BootstrapThenPrologue()
        {
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;

            Assert.GreaterOrEqual(scenes.Length, 2);
            Assert.AreEqual(BOOTSTRAP, scenes[0].path);
            Assert.AreEqual(SCENE, scenes[1].path);
            Assert.IsTrue(scenes[1].enabled);
        }

        [Test]
        public void TheEnd_LoadsArea1_AnEnabledSceneOfTheBuildList()
        {
            string next = One<PrologueEndScreen>().NextScene;

            Assert.AreEqual("Area1", next);
            Assert.IsTrue(EditorBuildSettings.scenes.Any(s => s.enabled && s.path.EndsWith($"/{next}.unity")));
        }

        [Test]
        public void Tilemaps_GroundAndOneWay_OneWayThroughAnEffector()
        {
            Tilemap ground = Map("Ground");
            Tilemap oneWay = Map("OneWay");

            Assert.Greater(ground.GetUsedTilesCount(), 0);
            Assert.Greater(oneWay.GetUsedTilesCount(), 0);
            Assert.IsNotNull(ground.GetComponent<CompositeCollider2D>());
            var composite = oneWay.GetComponent<CompositeCollider2D>();
            Assert.IsTrue(composite.usedByEffector);
            Assert.IsTrue(oneWay.GetComponent<PlatformEffector2D>().useOneWay);
        }

        private static T Tile<T>(string path) where T : Object
        {
            var tile = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.IsNotNull(tile, path);
            return tile;
        }

        private static TileBase[] UsedTiles(Tilemap map)
        {
            var used = new TileBase[map.GetUsedTilesCount()];
            map.GetUsedTilesNonAlloc(used);
            return used;
        }

        [Test]
        public void Tiles_CourtyardOnly_NoGreyboxLeft()
        {
            var solid = Tile<TileBase>(COURTYARD + "tile_courtyard_solid.asset");
            var oneWay = Tile<TileBase>(COURTYARD + "tile_courtyard_oneway.asset");
            var greySolid = Tile<TileBase>(GREYBOX_SOLID);
            var greyOneWay = Tile<TileBase>(GREYBOX_ONE_WAY);

            CollectionAssert.AreEqual(new[] { solid }, UsedTiles(Map("Ground")));
            CollectionAssert.AreEqual(new[] { oneWay }, UsedTiles(Map("OneWay")));
            foreach (Tilemap map in All<Tilemap>())
            {
                CollectionAssert.DoesNotContain(UsedTiles(map), greySolid, map.name);
                CollectionAssert.DoesNotContain(UsedTiles(map), greyOneWay, map.name);
            }
        }

        [Test]
        public void Decor_NoCollider_DrawnOverTheTilesAndUnderEveryCharacter()
        {
            Tilemap decor = Map("Decor");
            var renderer = decor.GetComponent<TilemapRenderer>();
            int Order(string name) => Map(name).GetComponent<TilemapRenderer>().sortingOrder;
            SpriteRenderer[] characters = All<RhythmEnemy>().Cast<Component>()
                .Concat(All<ElderActor>()).Concat(All<PlayerMotor>())
                .SelectMany(c => c.GetComponentsInChildren<SpriteRenderer>(true)).ToArray();

            Assert.IsEmpty(decor.GetComponents<Collider2D>());
            foreach (TileBase tile in UsedTiles(decor))
                Assert.AreEqual(UnityEngine.Tilemaps.Tile.ColliderType.None, ((UnityEngine.Tilemaps.Tile)tile).colliderType, tile.name);
            Assert.Greater(renderer.sortingOrder, Order("Ground"));
            Assert.Greater(renderer.sortingOrder, Order("OneWay"));
            Assert.IsNotEmpty(characters);
            foreach (SpriteRenderer sr in characters)
            {
                Assert.AreEqual(renderer.sortingLayerID, sr.sortingLayerID, sr.name);
                Assert.Less(renderer.sortingOrder, sr.sortingOrder, $"{sr.transform.root.name}/{sr.name}");
            }
        }

        [Test]
        public void Hall_TwoFiveTileBeams_EachWithAColumnOnTheGround()
        {
            Tilemap oneWay = Map("OneWay");
            Tilemap decor = Map("Decor");
            Tilemap ground = Map("Ground");
            var head = Tile<TileBase>(COURTYARD + "tile_courtyard_column_head.asset");
            var shaft = Tile<TileBase>(COURTYARD + "tile_courtyard_column_shaft.asset");
            var foot = Tile<TileBase>(COURTYARD + "tile_courtyard_column_foot.asset");

            for (int x = HALL_FROM; x <= HALL_TO; x++)
            {
                bool beam = BEAMS.Any(b => x >= b.from && x <= b.to);
                Assert.AreEqual(beam, oneWay.HasTile(new Vector3Int(x, BEAM_ROW, 0)), $"beam at x {x}");
            }
            foreach (int x in COLUMN_X)
            {
                Assert.IsTrue(BEAMS.Any(b => x == (b.from + b.to) / 2), $"column x {x} under a beam middle");
                Assert.AreSame(head, decor.GetTile(new Vector3Int(x, BEAM_ROW, 0)), $"head x {x}");
                for (int y = 2; y < BEAM_ROW; y++) Assert.AreSame(shaft, decor.GetTile(new Vector3Int(x, y, 0)), $"shaft x {x} y {y}");
                Assert.AreSame(foot, decor.GetTile(new Vector3Int(x, 1, 0)), $"foot x {x}");
                Assert.IsTrue(ground.HasTile(new Vector3Int(x, 0, 0)), $"ground under x {x}");
            }
            Assert.AreEqual(COLUMN_X.Length * BEAM_ROW, CountTiles(decor), "only the two columns on Decor");
        }

        private static int CountTiles(Tilemap map)
        {
            int n = 0;
            foreach (Vector3Int c in map.cellBounds.allPositionsWithin) if (map.HasTile(c)) n++;
            return n;
        }

        private const float PLAYER_MID_Y = 0.8f; // Player.prefab box 1.6 high

        [Test]
        public void DartThrower_OnTheFirstRoofColumn_FacingLeft()
        {
            Tilemap ground = Map("Ground");
            var thrower = (RhythmEnemy)Field(One<PrologueDirector>(), "dartThrower");
            Vector3 p = thrower.transform.position;

            Assert.AreEqual(98.5f, p.x, 1e-4f);
            Assert.AreEqual(5f, p.y, 1e-4f, "feet on the roof (rows 1-4)");
            Assert.IsTrue(ground.HasTile(new Vector3Int(98, 4, 0)), "roof under it");
            Assert.IsFalse(ground.HasTile(new Vector3Int(97, 4, 0)), "the roof's first column");
            var darts = (DartThrower)thrower;
            Assert.Less(darts.FlightEnd(new Vector2(90f, 1f)).x, p.x, "the darts end on the side facing the yard");
            Assert.Greater(darts.FlightEnd(new Vector2(104f, 5f)).x, p.x);
        }

        [Test]
        public void DartLine_ToADiscipleInTheYardSixToTenAway_CutsNoRoofTile()
        {
            Tilemap ground = Map("Ground");
            var darts = (DartThrower)Field(One<PrologueDirector>(), "dartThrower");
            float tx = darts.transform.position.x;

            for (float d = 6f; d <= 10f + 1e-4f; d += 0.25f)
            {
                var feet = new Vector2(tx - d, 1f);
                Vector2 from = feet + Vector2.up * PLAYER_MID_Y;
                Vector2 to = darts.FlightEnd(feet);
                for (float s = 0f; s <= 1f; s += 0.002f)
                {
                    Vector2 q = Vector2.Lerp(from, to, s);
                    var cell = new Vector3Int(Mathf.FloorToInt(q.x), Mathf.FloorToInt(q.y), 0);
                    Assert.IsFalse(ground.HasTile(cell), $"Disciple {d:0.00} u away: the line crosses {cell}");
                }
            }
        }

        [Test]
        public void DebugKeys_OnTheDirector_ReadoutOn_EnabledInTheScene()
        {
            var debug = One<PrologueDebug>();

            Assert.IsTrue(debug.enabled && debug.gameObject.activeInHierarchy);
            Assert.AreSame(One<PrologueDirector>(), Field(debug, "director"));
            Assert.IsTrue((bool)Field(debug, "showReadout"), "the readout shows without switching anything on");
        }

        [TestCase(true, 1, true)]
        [TestCase(true, 8, true)]
        [TestCase(false, 4, false)] // a digit alone does nothing (no Ctrl: the Editor takes Ctrl + digit)
        [TestCase(true, 9, false)]
        [TestCase(true, 0, false)]
        public void DebugJump_ShiftPlusOneToEight(bool shift, int digit, bool jumps)
        {
            Assert.AreEqual(jumps, PrologueDebug.IsJump(shift, digit));
        }

        [Test]
        public void EightRespawnPoints_EachOnFloor()
        {
            PrologueDirector director = One<PrologueDirector>();
            Tilemap ground = Map("Ground");

            for (int beat = 1; beat <= 8; beat++)
            {
                Vector2 p = director.Layout.RespawnPoint(beat);
                var cell = new Vector3Int(Mathf.FloorToInt(p.x), Mathf.RoundToInt(p.y), 0);
                Assert.IsTrue(ground.HasTile(cell + Vector3Int.down), $"beat {beat}: floor under {p}");
                Assert.IsFalse(ground.HasTile(cell), $"beat {beat}: free at {p}");
            }
        }

        [Test]
        public void ArenaWalls_OffAtStart_InnerFacesOnTheEdges()
        {
            PrologueDirector director = One<PrologueDirector>();
            var walls = (PrologueDirector.ArenaWalls[])Field(director, "arenaWalls");

            Assert.AreEqual(PrologueEnums.AllArenas.Count(), walls.Length);
            foreach (PrologueDirector.ArenaWalls w in walls)
            {
                Assert.IsFalse(w.walls.activeSelf, $"{w.arena} off");
                Vector2 edges = director.Layout.Edges(w.arena);
                BoxCollider2D[] boxes = w.walls.GetComponentsInChildren<BoxCollider2D>(true);
                Assert.AreEqual(2, boxes.Length);
                float left = boxes.Min(b => b.transform.position.x + b.size.x * 0.5f);
                float right = boxes.Max(b => b.transform.position.x - b.size.x * 0.5f);
                Assert.AreEqual(edges.x, left, 1e-4f, $"{w.arena} left face");
                Assert.AreEqual(edges.y, right, 1e-4f, $"{w.arena} right face");
                Assert.GreaterOrEqual(boxes[0].transform.position.y + boxes[0].size.y * 0.5f, 16f, "up to y 16 (Q6)");
            }
        }

        [Test]
        public void Enemies_HeldWithTheLeadOverride_AllButTheDartThrowerHidden()
        {
            PrologueDirector director = One<PrologueDirector>();

            foreach (string name in new[] { "saber", "spearman", "dartThrower", "banditLeft", "banditRight" })
            {
                var enemy = (RhythmEnemy)Field(director, name);
                Assert.IsTrue(enemy.IsHeld, name);
                Assert.AreEqual(LEAD, enemy.LeadTimeSeconds, 1e-5f, name);
                bool hidden = name != "dartThrower"; // the Saber and the Spearman come into arena A at their beat
                Assert.AreEqual(!hidden, enemy.gameObject.activeSelf, name);
            }
            Assert.IsFalse(((GameObject)Field(director, "sectLeader")).activeSelf);
            Assert.IsFalse(((GameObject)Field(director, "beam")).activeSelf);
        }

        [TestCase("saber", "Rhythm_Prologue_Saber", 1, 1)]
        [TestCase("spearman", "Rhythm_Prologue_Spearman", 1, 2)]
        [TestCase("dartThrower", "Rhythm_Prologue_DartThrower", 1, 1)]
        [TestCase("banditLeft", "Rhythm_Prologue_Bandits", 1, 2)]
        [TestCase("banditRight", "Rhythm_Prologue_Bandits", 1, 2)]
        public void Enemies_UseThePrologueHitCounts(string name, string rhythm, int minHits, int maxHits)
        {
            // DEV-28 spec G: data, not code in the director.
            var enemy = (RhythmEnemy)Field(One<PrologueDirector>(), name);

            Assert.AreEqual(rhythm, enemy.Rhythm.name);
            Assert.AreEqual(minHits, enemy.Rhythm.MinHits, name);
            Assert.AreEqual(maxHits, enemy.Rhythm.MaxHits, name);
            if (name == "spearman")
                CollectionAssert.AreEqual(new[] { 1, 2 }, enemy.Rhythm.HitPattern, "1, 2, 1, 2…");
            else
                CollectionAssert.IsEmpty(enemy.Rhythm.HitPattern);
        }

        [Test]
        public void SpearmanRhythm_AlternatesOneAndTwoThrusts()
        {
            var spearman = (RhythmEnemy)Field(One<PrologueDirector>(), "spearman");
            Sightless.Enemies.HitCountPicker picker = spearman.Rhythm.CreatePicker(12345);

            var hits = new int[6];
            for (int i = 0; i < hits.Length; i++) hits[i] = picker.Next();

            CollectionAssert.AreEqual(new[] { 1, 2, 1, 2, 1, 2 }, hits);
        }

        [Test]
        public void PlayerHealth_RespawnsThroughTheDirector()
        {
            PlayerHealth health = One<PlayerHealth>();

            Assert.AreSame(One<PrologueDirector>(), Field(health, "respawnOverride"));
        }

        [Test]
        public void NoSandboxDebugLayer()
        {
            Assert.IsEmpty(All<CombatDebugReadout>());
            Assert.IsEmpty(All<CombatSandboxKeys>());
            Assert.IsEmpty(All<DialogueSandboxKeys>());
            Assert.IsEmpty(All<HealthSandboxKeys>());
            Assert.IsEmpty(All<CameraDebugKeys>());
            Assert.IsEmpty(All<StrikeDebugVisual>());
            Assert.IsFalse(_scene.GetRootGameObjects().Any(g => g.name.StartsWith("Eyes closed", StringComparison.Ordinal)));
        }

        [Test]
        public void SystemLines_HaveTheirBlackScreen()
        {
            DialogueView view = One<DialogueView>();

            Assert.IsNotNull(Field(view, "systemRoot") as Object);
            Assert.IsNotNull(Field(view, "systemText") as Object);
        }
    }
}
