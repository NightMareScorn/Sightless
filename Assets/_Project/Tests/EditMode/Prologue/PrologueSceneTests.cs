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
    /// Sect Leader are hidden; there is no sandbox debug layer (F1 black, readout, sandbox keys, reach box).
    /// </summary>
    public class PrologueSceneTests
    {
        private const string SCENE = "Assets/_Project/Scenes/Prologue.unity";
        private const string BOOTSTRAP = "Assets/_Project/Scenes/Bootstrap.unity";
        private const float LEAD = 1.5f;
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
        public void Enemies_HeldWithTheLeadOverride_BanditsAndSectLeaderHidden()
        {
            PrologueDirector director = One<PrologueDirector>();

            foreach (string name in new[] { "saber", "spearman", "dartThrower", "banditLeft", "banditRight" })
            {
                var enemy = (RhythmEnemy)Field(director, name);
                Assert.IsTrue(enemy.IsHeld, name);
                Assert.AreEqual(LEAD, enemy.LeadTimeSeconds, 1e-5f, name);
                bool hidden = name.StartsWith("bandit", StringComparison.Ordinal);
                Assert.AreEqual(!hidden, enemy.gameObject.activeSelf, name);
            }
            Assert.IsFalse(((GameObject)Field(director, "sectLeader")).activeSelf);
            Assert.IsFalse(((GameObject)Field(director, "beam")).activeSelf);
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
