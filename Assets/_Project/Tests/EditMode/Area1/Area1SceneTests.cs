using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Sightless.CameraRig;
using Sightless.Combat;
using Sightless.Dialogue;
using Sightless.EditorTools.Area1;
using Sightless.Enemies;
using Sightless.Player;
using Sightless.UI;
using Sightless.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace Sightless.Tests.Area1
{
    /// <summary>
    /// LD-02: the committed Area1 scene. Checks what must stay true after edits by hand: third in the build list, 20 enemies
    /// with their lead, patrol and gate, every enemy in one room, three Shrines in menu order, spikes with SafeGround and help,
    /// the arena and the Ash gate, the canvases' order, one background, no sandbox debug layer.
    /// </summary>
    public class Area1SceneTests
    {
        private const string SCENE = "Assets/_Project/Scenes/Area1.unity";
        private const float EPS = 1e-3f;

        [SetUp]
        public void SetUp() => EditorSceneManager.OpenScene(SCENE, OpenSceneMode.Single);

        [TearDown]
        public void TearDown() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        private static T[] All<T>() where T : Component =>
            SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();

        private static SerializedProperty Field(Object o, string name) => new SerializedObject(o).FindProperty(name);

        private static Room RoomOf(string id) => All<Room>().Single(r => r.name.StartsWith(id + " "));

        [Test]
        public void BuildList_HasArea1Third_AfterThePrologue()
        {
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;

            Assert.AreEqual("Assets/_Project/Scenes/Prologue.unity", scenes[1].path);
            Assert.AreEqual(SCENE, scenes[2].path);
            Assert.IsTrue(scenes[2].enabled);
        }

        [Test]
        public void TwentyEnemies_EachWithTheLeadOfItsRoom_AndAUniqueName()
        {
            RhythmEnemy[] all = All<RhythmEnemy>();
            Assert.AreEqual(1, all.OfType<Gatekeeper>().Count(), "DEV-15: the boss, in R18");
            RhythmEnemy[] enemies = all.Where(e => !(e is Gatekeeper)).ToArray();

            Assert.AreEqual(7, enemies.OfType<SaberBandit>().Count());
            Assert.AreEqual(7, enemies.OfType<Spearman>().Count());
            Assert.AreEqual(6, enemies.OfType<DartThrower>().Count());
            CollectionAssert.AllItemsAreUnique(enemies.Select(e => e.name), "the name seeds the hit counts");
            foreach (RhythmEnemy e in enemies)
            {
                Room room = All<Room>().Single(r => r.Enemies.Contains(e));
                Assert.AreEqual(Area1Data.LeadOf(room.name.Split(' ')[0]), e.LeadTimeSeconds, EPS, e.name);
                StringAssert.DoesNotContain("Prologue", AssetDatabase.GetAssetPath(e.Rhythm));
                StringAssert.DoesNotContain("Prologue", AssetDatabase.GetAssetPath(e.Profile));
                Assert.IsFalse(e.IsHeld, e.name);
            }
        }

        [Test]
        public void EveryLead_IsLongerThanTell2_SoTheSoundsFit()
        {
            foreach (RhythmEnemy e in All<RhythmEnemy>())
                Assert.Greater(e.LeadTimeSeconds, e.Attack.Tell2OffsetSeconds, e.name);
        }

        [Test]
        public void SabersAndSpearmen_PatrolAroundTheirStart_DartThrowersStandAndNeedALineOfSight()
        {
            foreach (RhythmEnemy e in All<RhythmEnemy>().Where(x => !(x is Gatekeeper)))
            {
                EnemyAi ai = e.GetComponent<EnemyAi>();
                Assert.AreEqual(e is DartThrower, ai == null, e.name);
                Assert.AreEqual(e is DartThrower, e.GetComponent<LineOfSightGate>() != null, e.name);
                if (ai == null) continue;
                float min = Field(ai, "patrolMinX").floatValue, max = Field(ai, "patrolMaxX").floatValue;
                Assert.Less(min, max, e.name);
                Assert.That(e.transform.position.x, Is.InRange(min, max), e.name);
            }
        }

        [Test]
        public void PlaytestMenu_UsesTheArea1PlayerAndGatekeeperEntrance()
        {
            var menu = All<Area1PlaytestMenu>().Single();
            Assert.AreSame(RoomOf("R14"), Field(menu, "gatekeeperEntrance").objectReferenceValue);
            Assert.AreSame(All<PlayerHealth>().Single(), Field(menu, "health").objectReferenceValue);
            Assert.AreSame(All<CombatDirector>().Single(), Field(menu, "combat").objectReferenceValue);
            Assert.AreSame(All<ShrineTeleporter>().Single(), Field(menu, "teleporter").objectReferenceValue);
            Assert.AreSame(All<GatekeeperEncounter>().Single(), Field(menu, "encounter").objectReferenceValue);
            Assert.AreSame(All<Gatekeeper>().Single(), Field(menu, "boss").objectReferenceValue);
            Assert.IsFalse(menu.GodMode);
        }

        [Test]
        public void GatekeeperEncounter_ReferencesFinalRoarAndDeathClips()
        {
            var encounter = new SerializedObject(All<GatekeeperEncounter>().Single());
            Assert.AreEqual("Assets/_Project/Audio/SFX/sfx_b1_roar.wav",
                AssetDatabase.GetAssetPath(encounter.FindProperty("roarClip").objectReferenceValue));
            Assert.AreEqual("Assets/_Project/Audio/SFX/sfx_b1_death.wav",
                AssetDatabase.GetAssetPath(encounter.FindProperty("deathClip").objectReferenceValue));
        }

        [Test]
        public void TheSceneHasTheRoomsOfTheTable_SmallestFirst()
        {
            Room[] rooms = All<RoomTracker>().Single().Rooms.ToArray();

            Assert.AreEqual(Area1Data.ROOMS.Length + 1, rooms.Length, "the table's rooms and R18 (DEV-15)");
            float[] areas = rooms.Select(r => r.Bounds.width * r.Bounds.height).ToArray();
            CollectionAssert.IsOrdered(areas);
            Assert.IsTrue(RoomOf("R18").IsBossRoom);
            foreach (Area1Room r in Area1Data.ROOMS)
            {
                Rect b = RoomOf(r.Id).Bounds;
                Assert.AreEqual(r.Bounds.center, b.center, r.Id);
                Assert.AreEqual(r.Bounds.size, b.size, r.Id);
            }
        }

        [Test]
        public void ThreeShrines_AshCourtyardGate_InMenuOrder()
        {
            DreamLoop loop = All<DreamLoop>().Single();

            CollectionAssert.AreEqual(new[] { "ash", "courtyard", "gate" }, loop.Shrines.OrderBy(s => s.Order).Select(s => s.Id));
            CollectionAssert.AreEqual(new[] { ShrineKind.Ash, ShrineKind.Waypoint, ShrineKind.Rest },
                loop.Shrines.OrderBy(s => s.Order).Select(s => s.Kind));
            Assert.AreEqual(new Vector2(122.5f, 9f), loop.FindShrine("courtyard").StandPoint);
            Assert.AreEqual(new Vector2(384.5f, -4f), loop.FindShrine("gate").StandPoint);
            Assert.IsTrue(loop.TryGetWakePoint(out Vector2 wake));
            Assert.AreEqual(new Vector2(-9.5f, 0f), wake);
            Assert.AreSame(loop, Field(All<PlayerHealth>().Single(), "dreamLoop").objectReferenceValue);
        }

        [Test]
        public void DoorsAndTeapot_HaveUniqueIds_AndStandWhereTheMapSays()
        {
            ShortcutDoor door = All<ShortcutDoor>().Single();
            Teapot pot = All<Teapot>().Single();
            CourtyardGate gate = All<CourtyardGate>().Single();

            CollectionAssert.AllItemsAreUnique(new[] { door.Id, gate.Id });
            Assert.AreEqual(DoorSide.Right, door.OpenSide);
            Assert.AreEqual(Rect.MinMaxRect(137f, 9f, 138f, 12f), door.Bounds);
            Assert.AreEqual(new Vector3(77.5f, -8f, 0f), pot.transform.position);
            Assert.AreSame(RoomOf("R7"), pot.GetComponentInParent<Room>());
        }

        [Test]
        public void EverySpikeStrip_HasSafeGround_AndAnAssistZoneAroundIt_InItsRoom()
        {
            SpikeStrip[] strips = All<SpikeStrip>();

            Assert.AreEqual(11, strips.Length);
            foreach (SpikeStrip s in strips)
            {
                Room room = s.GetComponentInParent<Room>();
                Rect zone = s.Zone.Bounds;
                Assert.IsTrue(room.Hazards.Contains(s.Zone), s.name);
                Assert.IsTrue(room.AssistZones.Any(a => a.Bounds.xMin < zone.xMin && a.Bounds.xMax > zone.xMax
                    && a.Bounds.yMax > zone.yMax), $"assist at {zone}");
                Assert.IsTrue(room.SafeGrounds.Any(g => g.Point.x < zone.xMin), $"SafeGround left of {zone}");
                foreach (SafeGround g in room.SafeGrounds)
                    Assert.IsFalse(zone.Overlaps(new Rect(g.Point.x - 0.3f, g.Point.y, 0.6f, 1.6f)), $"{g.name} on spikes");
            }
        }

        [Test]
        public void TheArena_HasTwoOpenDoors_AndComesBackWithTheDreamLoop()
        {
            ArenaLock arena = All<ArenaLock>().Single();
            SerializedProperty doors = Field(arena, "doors");
            LockDoor[] lockDoors = { (LockDoor)doors.GetArrayElementAtIndex(0).objectReferenceValue,
                (LockDoor)doors.GetArrayElementAtIndex(1).objectReferenceValue };

            Assert.AreEqual(new Vector3(194.5f, 9f, 0f), lockDoors[0].transform.position);
            Assert.AreEqual(new Vector3(241.5f, 4f, 0f), lockDoors[1].transform.position);
            Assert.IsTrue(lockDoors.All(d => !d.IsClosed && !d.GetComponent<BoxCollider2D>().enabled));
            Assert.AreEqual(Rect.MinMaxRect(195f, 4f, 241f, 19f), arena.Arena);
            Assert.AreEqual(3, ((Room)Field(arena, "room").objectReferenceValue).Enemies.Count);
            SerializedProperty list = Field(All<DreamLoop>().Single(), "resettables");
            Assert.AreEqual(2, list.arraySize, "the arena and the Gatekeeper encounter (DEV-15)");
            Assert.AreSame(arena, list.GetArrayElementAtIndex(0).objectReferenceValue);
            Assert.IsInstanceOf<GatekeeperEncounter>(list.GetArrayElementAtIndex(1).objectReferenceValue);
            Tilemap ground = All<Tilemap>().Single(t => t.name == "Ground");
            Assert.IsTrue(ground.HasTile(new Vector3Int(194, 12, 0)), "the lintel: no way over the closed left door");
        }

        [Test]
        public void OpenDoors_AreEmptyWays_AndTheBossDoorLooksClosed()
        {
            foreach (LockDoor d in All<LockDoor>())
            {
                var body = (SpriteRenderer)Field(d, "body").objectReferenceValue;
                d.SetClosed(false);
                Assert.IsFalse(body.enabled, $"{d.name}, open");
                d.SetClosed(true);
                Assert.IsTrue(body.enabled, $"{d.name}, closed");
                Assert.AreEqual("prop_shortcut_door_0", body.sprite.name);
            }
            Assert.AreEqual(4, All<LockDoor>().Length, "two arena doors, the courtyard gate, the Gatekeeper's door (DEV-15)");

            ShortcutDoor shortcut = All<ShortcutDoor>().Single();
            var panel = (SpriteRenderer)Field(shortcut, "body").objectReferenceValue;
            Assert.IsTrue(panel.enabled);
            shortcut.Model.ForceOpen();
            typeof(ShortcutDoor).GetMethod("Apply", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(shortcut, null);
            Assert.IsFalse(panel.enabled, "shortcut, open");

        }

        [Test]
        public void TheAshShrine_HasTheMaster_AClosedGate_AndTheOpening()
        {
            LockDoor gate = All<CourtyardGate>().Single().GetComponent<LockDoor>();
            NpcTalkDriver master = All<NpcTalkDriver>().Single();

            Assert.IsTrue(gate.IsClosed && gate.GetComponent<BoxCollider2D>().enabled);
            Assert.AreEqual(new Vector3(0.5f, 0f, 0f), gate.transform.position);
            Assert.AreEqual(new Vector3(-4.5f, 0f, 0f), master.transform.position);
            Assert.IsEmpty(master.GetComponentsInChildren<Collider2D>(true), "nothing blocks or hits the Master");
            Assert.IsTrue(master.GetComponentInChildren<SpriteRenderer>().flipX, "faces left");
            Assert.AreEqual(1, All<Area1Intro>().Length);
            Assert.AreEqual(-12.5f, All<PlayerHealth>().Single().transform.position.x, EPS, "the Disciple lies at W");
        }

        [Test]
        public void TheVignette_IsUnderEveryOtherCanvas_AndTheBossLineOverTheFade()
        {
            Canvas Of<T>() where T : Component => All<T>().First().GetComponentInParent<Canvas>(true);
            int vignette = Of<VisionVignette>().sortingOrder;
            int hud = Of<HealthBarView>().sortingOrder;
            int fade = Of<ScreenFader>().sortingOrder;
            int boss = GameObject.Find("Boss door message").GetComponent<Canvas>().sortingOrder;

            Assert.AreEqual(1, All<VisionVignette>().Length);
            Assert.Less(vignette, hud);
            Assert.Less(hud, fade);
            Assert.Less(fade, boss);
            Assert.AreEqual(vignette, All<Canvas>().Min(c => c.sortingOrder));
            VisionVignette sight = All<VisionVignette>().Single();
            Assert.AreEqual(0.45f, sight.ClearRadius, EPS);
            Assert.AreEqual(0.8f, sight.EdgeAlpha, EPS);
            Assert.AreEqual("Sightless/UI/Vision Vignette", Field(sight, "shader").objectReferenceValue.name);
        }

        [Test]
        public void DreamReset_OpensTheDoor_AndPutsTheGatekeeperBack()
        {
            GatekeeperEncounter encounter = All<GatekeeperEncounter>().Single();
            var boss = All<Gatekeeper>().Single();
            var door = (LockDoor)Field(encounter, "arenaDoor").objectReferenceValue;
            door.SetClosed(true);

            encounter.OnDreamReset();

            Assert.IsFalse(door.IsClosed);
            Assert.IsFalse(boss.FightStarted);
            Assert.AreEqual(417f, boss.transform.position.x, EPS);
            Assert.IsTrue(RoomOf("R18").Enemies.Contains(boss));
        }

        [Test]
        public void TheBossDoor_IsAtTheMapsG_InItsOwnRoom()
        {
            GatekeeperEncounter door = All<GatekeeperEncounter>().Single();

            Assert.AreEqual(new Vector3(400.5f, -4f, 0f), door.transform.position);
            Assert.AreSame(RoomOf("R14"), door.GetComponentInParent<Room>());
        }

        [Test]
        public void OneBackground_NotUnderTheCamera_SolidBelowTheLowestFloor()
        {
            ParallaxBackground background = All<ParallaxBackground>().Single();

            Assert.IsNull(background.transform.parent);
            Assert.AreEqual(-5f, background.GroundY, EPS);
            Assert.AreEqual(0f, background.transform.position.y, EPS);
        }

        [Test]
        public void CaveRooms_AreFilledWithNight_BehindTheTiles_AndNoOtherRoomLosesItsSky()
        {
            SpriteRenderer under = All<ParallaxBackground>().Single().Underground;
            SpriteRenderer[] nights = All<SpriteRenderer>().Where(s => s.name.StartsWith("Night ") && s.name != "Night R18").ToArray();

            CollectionAssert.AreEquivalent(Area1Data.CAVE_ROOMS.Select(id => $"Night {id}"), nights.Select(n => n.name));
            foreach (SpriteRenderer n in nights)
            {
                Rect room = RoomOf(n.name.Substring("Night ".Length)).Bounds;
                Assert.AreEqual(under.sortingOrder, n.sortingOrder, n.name);
                Assert.AreEqual(under.sortingLayerID, n.sortingLayerID, n.name);
                Assert.AreEqual(under.color, n.color, n.name);
                Assert.That(n.bounds.min.x, Is.LessThanOrEqualTo(room.xMin + EPS), n.name);
                Assert.That(n.bounds.min.y, Is.LessThanOrEqualTo(room.yMin + EPS), n.name);
                Assert.That(n.bounds.max.x, Is.GreaterThanOrEqualTo(room.xMax - EPS), n.name);
                Assert.That(n.bounds.max.y, Is.GreaterThanOrEqualTo(room.yMax - EPS), n.name);
            }
            Area1Map map = Area1Map.Load();
            foreach (Area1Room r in Area1Data.ROOMS.Where(r => !Area1Data.CAVE_ROOMS.Contains(r.Id)))
            for (int x = r.XMin; x <= r.XMax; x++)
            for (int y = Mathf.Max(r.YMin, -4); y <= r.YMax; y++) // below -5 the background is Night anyway
                if (!map.IsGround(x, y))
                    Assert.IsFalse(nights.Any(n => n.bounds.Contains(new Vector3(x + 0.5f, y + 0.5f, n.transform.position.z))),
                        $"{r.Id} ({x}, {y})");
        }

        // Feet on the edge of the pit, row of its spikes.
        [TestCase("R3", 9f, 3f)]
        [TestCase("R8", -18f, -26f)]
        [TestCase("R9", -11f, -18f)]
        public void FromTheEdgeOfADeepPit_TheSpikesAndTheHeadAreInTheFrame(string id, float edgeY, float spikesY)
        {
            const float HEAD = 1.7f, HEAD_ROOM = 1f, SPIKES_SEEN = 0.4f;
            var config = (CameraConfig)Field(All<GameCamera>().Single(), "config").objectReferenceValue;
            Room room = RoomOf(id);
            float half = config.ViewHeight * 0.5f;
            float offset = room.GetComponent<CameraRoom>().TargetOffsetAt(edgeY);
            float centre = Mathf.Clamp(edgeY + config.TargetOffset.y + offset, room.Bounds.yMin + half, room.Bounds.yMax - half);

            Assert.AreEqual(Area1Data.ROOMS.Single(r => r.Id == id).CameraOffsetY, offset, EPS);
            Assert.Less(centre - half, spikesY + 0.5f - SPIKES_SEEN, "the spikes (0.5 u tall)");
            Assert.Greater(centre + half, edgeY + HEAD + HEAD_ROOM, "the head");
        }

        [Test]
        public void OnTheUpperFloorOfR9_TheCameraIsNotLowered_SoTheDartThrowerIsInTheFrame()
        {
            const float LOWER_FLOOR = -11f, FULL_JUMP = 6f, UPPER_FLOOR = -4f, BODY = 1.5f;
            var config = (CameraConfig)Field(All<GameCamera>().Single(), "config").objectReferenceValue;
            Room room = RoomOf("R9");
            var camera = room.GetComponent<CameraRoom>();
            float dart = room.Enemies.OfType<DartThrower>().Single().transform.position.y;

            Assert.AreEqual(0f, camera.TargetOffsetAt(UPPER_FLOOR), EPS);
            Assert.AreEqual(camera.TargetOffsetY, camera.TargetOffsetAt(LOWER_FLOOR + FULL_JUMP), EPS, "no jolt in a jump");
            Assert.Greater(UPPER_FLOOR + config.TargetOffset.y + config.ViewHeight * 0.5f, dart + BODY);
            Assert.AreEqual(-3.5f, RoomOf("R8").GetComponent<CameraRoom>().TargetOffsetAt(0f), EPS, "other rooms: at any height");
        }

        [Test]
        public void TheCamera_SlidesBetweenRooms()
        {
            Assert.AreEqual(0.35f, Field(All<GameCamera>().Single(), "roomBlendSeconds").floatValue, EPS);
        }

        [Test]
        public void Tiles_AreAshStone_AndTheDecorHasNoCollider()
        {
            Tilemap ground = All<Tilemap>().Single(t => t.name == "Ground");
            Tilemap oneWay = All<Tilemap>().Single(t => t.name == "OneWay");
            Tilemap decor = All<Tilemap>().Single(t => t.name == "Decor");

            Assert.AreEqual("tile_courtyard_ash_solid", ground.GetTile(new Vector3Int(5, -1, 0)).name);
            Assert.IsTrue(oneWay.GetComponent<PlatformEffector2D>().useOneWay);
            Assert.IsTrue(oneWay.GetComponent<CompositeCollider2D>().usedByEffector);
            Assert.IsNull(decor.GetComponent<Collider2D>());
            Assert.Greater(decor.GetUsedTilesCount(), 3, "columns and ropes");
            for (int x = 119; x <= 136; x++)
            for (int y = 8; y <= 15; y++)
                Assert.IsFalse(decor.HasTile(new Vector3Int(x, y, 0)), $"rope in R4 at ({x}, {y})");
            foreach (Vector3Int c in decor.cellBounds.allPositionsWithin)
                if (oneWay.HasTile(c) && decor.HasTile(c))
                    Assert.AreNotEqual("tile_courtyard_rope", decor.GetTile(c).name, $"a rope runs through the beam at {c}");
        }

        [Test]
        public void TheElder_DoesNotCallTheWeapons()
        {
            CollectionAssert.IsEmpty(All<CombatCallouts>(), "the Elder's \"Saber!\" belongs to the Prologue");
        }

        [Test]
        public void NoSandboxKeysOrReadouts()
        {
            string[] debug = All<MonoBehaviour>().Where(m => m != null).Select(m => m.GetType().Name)
                .Where(n => n.Contains("Sandbox") || n.Contains("Readout") || n.Contains("DebugKeys")).ToArray();

            CollectionAssert.IsEmpty(debug);
        }
    }

    /// <summary>LD-02, plan Q7: which beams hang by ropes, and from what.</summary>
    public class Area1RopesTests
    {
        private static Area1Map Map(params string[] rowsFromTheTop)
        {
            string text = string.Empty;
            for (int i = 0; i < rowsFromTheTop.Length; i++)
                text += $"{rowsFromTheTop.Length - 1 - i,4} {rowsFromTheTop[i]}\n";
            return Area1Map.Parse(text);
        }

        private static Vector2Int At(int column, int row) => new Vector2Int(Area1Map.FIRST_X + column, row);

        [Test]
        public void AFreeBeam_HangsByBothEnds_FromTheStoneAbove()
        {
            var ropes = Area1Ropes.Plan(Map("#######", "#.....#", "#.....#", "#.===.#", "#.....#", "#######"));

            Assert.AreEqual(6, ropes.Count);
            foreach (int x in new[] { 2, 4 })
            {
                Assert.AreEqual(Area1RopePiece.Knot, ropes[At(x, 2)]);
                Assert.AreEqual(Area1RopePiece.Rope, ropes[At(x, 3)]);
                Assert.AreEqual(Area1RopePiece.Hook, ropes[At(x, 4)]);
            }
        }

        [Test]
        public void AnEndInTheWall_OrABeamOnAColumn_HasNoRope()
        {
            var inWall = Area1Ropes.Plan(Map("######", "#....#", "#....#", "#===.#", "######"));
            CollectionAssert.AreEquivalent(new[] { At(3, 1), At(3, 2), At(3, 3) }, inWall.Keys);

            CollectionAssert.IsEmpty(Area1Ropes.Plan(Map("#######", "#.....#", "#.===.#", "#..!..#", "#######")));
        }

        [Test]
        public void ABeamUnderAnother_HangsFromIt_TheRopeStoppingThere()
        {
            var ropes = Area1Ropes.Plan(Map("#####", "#...#", "#.==.", "#...#", "#.==.", "#...#", "#####"));

            Assert.AreEqual(Area1RopePiece.Knot, ropes[At(2, 2)]);
            Assert.AreEqual(Area1RopePiece.Hook, ropes[At(2, 4)], "the lower rope starts at the upper beam");
            Assert.AreEqual(Area1RopePiece.Hook, ropes[At(2, 5)]);
        }

        [Test]
        public void TheMap_HasNoRopeThroughABeam_NorOutOfTheWell()
        {
            Area1Map map = Area1Map.Load();
            var ropes = Area1Ropes.Plan(map);

            Assert.IsNotEmpty(ropes);
            foreach (var c in ropes)
                Assert.IsFalse(c.Value == Area1RopePiece.Rope && map.OneWay.Contains(c.Key), $"through the beam at {c.Key}");
            Assert.IsFalse(ropes.Keys.Any(c => c.x >= 119 && c.x <= 136 && c.y >= 8), "ropes in R4, through its floor");
        }

        [Test]
        public void TheMap_HasRopesOnlyInFreeCells()
        {
            Area1Map map = Area1Map.Load();

            foreach (Vector2Int c in Area1Ropes.Plan(map).Keys)
                Assert.IsFalse(map.Ground.Contains(c) || map.Columns.Contains(c), $"rope at {c}");
        }
    }
}
