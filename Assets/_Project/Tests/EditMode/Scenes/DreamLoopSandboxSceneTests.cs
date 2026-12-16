using System.Linq;
using NUnit.Framework;
using Sightless.Enemies;
using Sightless.Player;
using Sightless.UI;
using Sightless.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sightless.Tests.Scenes
{
    /// <summary>
    /// DEV-14 spec F: the built Sandbox/DreamLoopSandbox has the three Shrines (Ash, Courtyard, Gate at rest), a shortcut
    /// door opening from the right, the teapot on the lower floor, the spike pit with SafeGround on both edges, three enemies,
    /// and the wiring of the dream loop; its paths fit the jump of PlayerMovementConfig (the plan's extra request): steps can
    /// be climbed, the drop hole cannot be climbed back, the spike pit can be jumped over and climbed out of.
    /// </summary>
    public class DreamLoopSandboxSceneTests
    {
        private const string SCENE = "Assets/_Project/Scenes/Sandbox/DreamLoopSandbox.unity";
        private const string MOVEMENT = "Assets/_Project/Data/Config/PlayerMovementConfig.asset";

        private static T[] All<T>() where T : Component =>
            SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();

        private static Rect Solid(string name)
        {
            var go = GameObject.Find(name);
            Assert.IsNotNull(go, name);
            Bounds b = go.GetComponent<BoxCollider2D>().bounds;
            return Rect.MinMaxRect(b.min.x, b.min.y, b.max.x, b.max.y);
        }

        private static PlayerMovementConfig Movement() => AssetDatabase.LoadAssetAtPath<PlayerMovementConfig>(MOVEMENT);

        [SetUp]
        public void SetUp() => EditorSceneManager.OpenScene(SCENE, OpenSceneMode.Single);

        [TearDown]
        public void TearDown() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        [Test]
        public void ThreeShrines_AshWaypointRest_InMapOrder_AndTheLoopWakesAtTheAsh()
        {
            DreamLoop loop = All<DreamLoop>().Single();

            CollectionAssert.AreEqual(new[] { "Ash Shrine", "Courtyard Shrine", "Gate Shrine" },
                loop.Shrines.Select(s => s.DisplayName).ToArray());
            CollectionAssert.AreEqual(new[] { ShrineKind.Ash, ShrineKind.Waypoint, ShrineKind.Rest },
                loop.Shrines.Select(s => s.Kind).ToArray());
            Assert.AreEqual("ash", loop.AshShrine.Id);
            Assert.IsTrue(loop.TryGetWakePoint(out Vector2 wake));
            Assert.AreEqual(6f, wake.x, 1e-4f);
        }

        [Test]
        public void ThePlayer_HasTheDreamLoop_AndTheHudHasTheMenuAndTheFade()
        {
            PlayerHealth health = All<PlayerHealth>().Single();
            var so = new SerializedObject(health);

            Assert.AreSame(All<DreamLoop>().Single(), so.FindProperty("dreamLoop").objectReferenceValue);
            Assert.IsNotNull(All<ShrineInteractor>().SingleOrDefault());
            Assert.IsNotNull(All<ShrineTeleporter>().SingleOrDefault());
            ShrineMenuView menu = All<ShrineMenuView>().Single();
            Assert.IsFalse(menu.IsOpen);
            ScreenFader fader = All<ScreenFader>().Single();
            Assert.Greater(fader.GetComponent<Canvas>().sortingOrder, All<Canvas>().Where(c => c != fader.GetComponent<Canvas>())
                .Max(c => c.sortingOrder), "the fade covers the HUD");
            Assert.IsNotNull(All<DreamLoopReadout>().SingleOrDefault());
        }

        [Test]
        public void TheShortcutDoor_OpensFromTheRight_OnTheCourtyardWall_UnderAWallTooHighToJump()
        {
            ShortcutDoor door = All<ShortcutDoor>().Single();
            Rect wall = Solid("Wall above the shortcut door");
            PlayerMovementConfig m = Movement();

            Assert.AreEqual(DoorSide.Right, door.OpenSide);
            Assert.IsFalse(door.IsOpen);
            Assert.AreEqual(wall.center.x, door.transform.position.x, 1e-4f);
            Assert.Greater(wall.yMax, m.JumpHeight + m.DoubleJumpHeight * m.AirJumps, "no way over the wall");
            Rect corridor = Solid("Floor (upper corridor)");
            Assert.AreEqual(wall.xMax, corridor.xMin, 1e-4f, "the corridor runs to the door's open side");
            Assert.AreEqual(0f, corridor.yMax, 1e-4f);
        }

        [Test]
        public void EveryShrineDoorAndTeapotId_IsSetAndUnique()
        {
            string[] ids = All<Shrine>().Select(s => s.Id).Concat(All<ShortcutDoor>().Select(d => d.Id))
                .Concat(All<Teapot>().Select(t => t.Id)).ToArray();

            Assert.AreEqual(5, ids.Length);
            Assert.IsTrue(ids.All(id => !string.IsNullOrEmpty(id)));
            CollectionAssert.AllItemsAreUnique(ids, "the loop remembers things by id");
        }

        [Test]
        public void TheTeapot_IsOnTheLowerFloor_InItsOwnRoom()
        {
            Teapot pot = All<Teapot>().Single();
            Room room = pot.GetComponentInParent<Room>();

            Assert.AreEqual(-12f, pot.transform.position.y, 1e-4f);
            Assert.IsNotNull(room);
            Assert.AreEqual(0, room.Enemies.Count);
        }

        [Test]
        public void ShrinesDoorAndTeapot_UseTheArea1Art_StandingOnTheirFloor()
        {
            const string DIR = "Assets/_Project/Art/Props/Area1/";
            void AssertBody(Component prop, string file)
            {
                var body = prop.transform.Find("Body").GetComponent<SpriteRenderer>();
                Assert.AreEqual(DIR + file, AssetDatabase.GetAssetPath(body.sprite), prop.name);
                Assert.AreEqual(prop.transform.position.y, body.bounds.min.y, 1e-4f, $"{prop.name} stands on its floor");
            }
            void AssertFrames(Component prop, string first, string second, string file)
            {
                var so = new SerializedObject(prop);
                Assert.AreEqual($"{file}_0", so.FindProperty(first).objectReferenceValue.name);
                Assert.AreEqual($"{file}_1", so.FindProperty(second).objectReferenceValue.name);
            }

            foreach (Shrine s in All<Shrine>())
            {
                AssertBody(s, "prop_shrine.png");
                AssertFrames(s, "unlitSprite", "litSprite", "prop_shrine");
            }
            ShortcutDoor door = All<ShortcutDoor>().Single();
            AssertBody(door, "prop_shortcut_door.png");
            AssertFrames(door, "closedSprite", "openSprite", "prop_shortcut_door");
            AssertBody(All<Teapot>().Single(), "prop_teapot.png");
        }

        [Test]
        public void TheArea1Background_IsThereOnce_OnTheUpperFloor_NotUnderTheCamera()
        {
            ParallaxBackground background = All<ParallaxBackground>().Single();

            Assert.IsNull(background.transform.parent);
            Assert.AreEqual(Vector3.zero, background.transform.position);
            Assert.AreEqual(-1f, background.GroundY, 1e-5f);
            Assert.AreEqual(Solid("Floor (upper corridor)").yMin, background.Underground.bounds.max.y, 1e-3f,
                "solid from the underside of the upper floor");
            Assert.AreEqual("Assets/_Project/Prefabs/World/Background_Area1.prefab",
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(background.gameObject));
            Assert.AreEqual(1, All<Camera>().Count(c => c.CompareTag("MainCamera")), "the layers follow Camera.main");
        }

        [Test]
        public void NoPlaceholderArtIsLeft_ExceptTheEPrompt()
        {
            string[] left = AssetDatabase.GetDependencies(SCENE, true)
                .Where(p => p.StartsWith("Assets/_Project/Art/") && p.Contains("/_placeholder/")).ToArray();

            CollectionAssert.AreEqual(new[] { "Assets/_Project/Art/UI/_placeholder/ui_prompt_e_ph.png" }, left);
        }

        [Test]
        public void TheSpikePit_IsFiveTilesOfSpikes_TwoDeep_WithSafeGroundOnBothEdges()
        {
            SpikeStrip strip = All<SpikeStrip>().Single();
            Rect zone = strip.Zone.Bounds;
            PlayerMovementConfig m = Movement();

            Assert.AreEqual(5, strip.Tiles);
            Assert.AreEqual(-2f, zone.yMin, 1e-4f);
            Assert.Less(2f, m.JumpHeight, "the pit can be climbed out of");
            float[] safe = strip.GetComponentInParent<Room>().GetComponentsInChildren<SafeGround>()
                .Select(s => s.transform.position.x).OrderBy(x => x).ToArray();
            Assert.AreEqual(2, safe.Length);
            Assert.Less(safe[0], zone.xMin);
            Assert.Greater(safe[1], zone.xMax);
            Assert.IsNotNull(PrefabUtility.GetCorrespondingObjectFromSource(strip.gameObject), "placed from Hazard_Spikes");
        }

        [Test]
        public void TheSteps_CanBeClimbed_ButTheDropHoleCannot()
        {
            PlayerMovementConfig m = Movement();
            float reach = m.JumpHeight + m.DoubleJumpHeight * m.AirJumps;
            float[] tops = { -12f, Solid("Step 1 (top -9)").yMax, Solid("Step 2 (top -6)").yMax, Solid("Step 3 (top -3)").yMax, 0f };

            for (int i = 1; i < tops.Length; i++)
                Assert.LessOrEqual(tops[i] - tops[i - 1], m.JumpHeight, $"step {i} is one jump");
            float drop = Solid("Floor (courtyard, left of the hole)").yMax - Solid("Lower floor (y -12)").yMax;
            Assert.Greater(drop, reach, "the drop hole cannot be climbed back");
        }

        [Test]
        public void ThreeEnemies_TwoPatrol_TheDartThrowerOnItsLedge_EachResetByOneRoom()
        {
            Assert.AreEqual(3, All<RhythmEnemy>().Length);
            Assert.AreEqual(2, All<EnemyAi>().Length);
            DartThrower darts = All<DartThrower>().Single();
            Assert.AreEqual(4f, darts.transform.position.y, 1e-4f);
            foreach (RhythmEnemy e in All<RhythmEnemy>())
                Assert.AreEqual(1, All<Room>().Count(r => r.Enemies.Contains(e)), $"{e.name} comes back with exactly one room");
        }
    }
}
