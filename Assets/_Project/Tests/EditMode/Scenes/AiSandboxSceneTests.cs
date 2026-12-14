using System.Linq;
using NUnit.Framework;
using Sightless.Enemies;
using Sightless.World;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sightless.Tests.Scenes
{
    /// <summary>
    /// DEV-25 H: the built Sandbox/AiSandbox has every situation of the spec: an edge, a pit, a wall hiding an enemy, two
    /// floors, a Dart Thrower on a high ledge, and two enemies on one floor; the patrolling enemies carry an EnemyAi with
    /// their patrol points, the Dart Thrower none.
    /// </summary>
    public class AiSandboxSceneTests
    {
        private const string SCENE = "Assets/_Project/Scenes/Sandbox/AiSandbox.unity";

        private static T[] All<T>() where T : Component =>
            SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();

        [SetUp]
        public void SetUp() => EditorSceneManager.OpenScene(SCENE, OpenSceneMode.Single);

        [TearDown]
        public void TearDown() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        [Test]
        public void FourPatrollingEnemies_WithTheirPatrolPoints_AndTheSharedConfig()
        {
            EnemyAi[] ais = All<EnemyAi>();

            Assert.AreEqual(4, ais.Length);
            foreach (EnemyAi ai in ais)
            {
                Assert.IsNotNull(ai.Config, ai.name);
                Assert.AreSame(ai.GetComponent<RhythmEnemy>(), ai.Enemy, ai.name);
                Assert.Less(ai.PatrolMinX, ai.PatrolMaxX, ai.name);
                Assert.IsInstanceOf<IEnemyAttackGate>(ai);
            }
            EnemyAi saber1 = ais.Single(a => a.name.StartsWith("Saber 1"));
            Assert.AreEqual(34f, saber1.PatrolMaxX, 1e-4f, "its patrol point lies past the edge at 30");
        }

        [Test]
        public void TheDartThrower_StandsOnAHighLedge_WithoutAi()
        {
            DartThrower darts = All<DartThrower>().Single();

            Assert.IsNull(darts.GetComponent<EnemyAi>());
            Assert.AreEqual(6f, darts.transform.position.y, 1e-4f);
        }

        [Test]
        public void TheLevel_HasTheEdge_ThePit_TheWalls_AndTheUpperOneWayFloor()
        {
            string[] names = { "Floor A (edge at 30)", "Pit floor (3 u wide, 3 u deep)", "Low wall (hides Spearman 1)",
                "Upper floor (one-way, y 5)", "Tall wall (B | C)", "Dart ledge (feet y 6)", "Floor C" };
            foreach (string n in names) Assert.IsNotNull(GameObject.Find(n), n);

            var upper = GameObject.Find("Upper floor (one-way, y 5)");
            Assert.IsTrue(upper.GetComponent<PlatformEffector2D>().useOneWay);
            Assert.IsTrue(upper.GetComponent<BoxCollider2D>().usedByEffector);
            Assert.IsNotNull(All<HazardZone>().SingleOrDefault(), "the pit");
        }

        [Test]
        public void TheRoom_ResetsEveryEnemy_AndThereIsAReadout()
        {
            Room room = All<Room>().Single();
            int enemies = All<RhythmEnemy>().Length;

            Assert.AreEqual(5, enemies);
            Assert.AreEqual(5, room.Enemies.Count, "a reset brings every enemy back");
            Assert.IsNotNull(All<AiDebugReadout>().SingleOrDefault());
            Assert.IsTrue(SceneManager.GetActiveScene().path.EndsWith("AiSandbox.unity"));
            Assert.IsNotNull(room);
        }
    }
}
