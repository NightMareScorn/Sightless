using System.Collections.Generic;
using NUnit.Framework;
using Sightless.Enemies;
using Sightless.Player;
using UnityEngine;

namespace Sightless.Tests.Enemies
{
    /// <summary>
    /// DEV-25: <see cref="Physics2DEnemyTerrain"/> against real 2D colliders in edit mode: edges, walls, one-way platforms
    /// (ground, not wall), and the bodies it must ignore (the player's kinematic body, enemy bodies).
    /// </summary>
    public class EnemyAiTerrainTests
    {
        private const float HALF = 0.4f;
        private const float HEIGHT = 1.8f;

        private readonly List<GameObject> _objects = new List<GameObject>();
        private Physics2DEnemyTerrain _terrain;

        [SetUp]
        public void SetUp()
        {
            Block("Floor", 0f, -1f, 20f, 0f); // top at y 0, edge at x 20
            _terrain = new Physics2DEnemyTerrain(null, HALF, HEIGHT);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _objects) Object.DestroyImmediate(go);
            _objects.Clear();
        }

        [Test]
        public void CanStep_OnTheFloor_IsTrue()
        {
            Sync();
            Assert.IsTrue(_terrain.CanStep(10f, 0f, 1, 0.05f));
        }

        [Test]
        public void CanStep_LeadingFootPastTheEdge_IsFalse()
        {
            Sync();

            Assert.IsTrue(_terrain.CanStep(19.5f, 0f, 1, 0.05f), "foot at 19.9");
            Assert.IsFalse(_terrain.CanStep(19.7f, 0f, 1, 0.05f), "foot at 20.1: off the edge");
            Assert.IsTrue(_terrain.CanStep(19.7f, 0f, -1, 0.05f), "walking away from the edge");
        }

        [Test]
        public void CanStep_IntoAWall_IsFalse_AwayFromIt_IsTrue()
        {
            Block("Wall", 12f, 0f, 13f, 3f);
            Sync();

            Assert.IsFalse(_terrain.CanStep(11.6f, 0f, 1, 0.05f));
            Assert.IsTrue(_terrain.CanStep(11.6f, 0f, -1, 0.05f));
            Assert.IsTrue(_terrain.CanStep(11f, 0f, 1, 0.05f));
        }

        [Test]
        public void OneWayPlatform_IsGroundToStandOn_ButNotAWall()
        {
            // Arrange: the floor ends at 20, a one-way platform continues it at the same height; another one crosses at
            // waist height ahead.
            Block("One-way floor", 20f, -0.2f, 24f, 0f).AddComponent<PlatformEffector2D>().useOneWay = true;
            Block("One-way ledge", 8f, 0.8f, 9f, 1.0f).AddComponent<PlatformEffector2D>().useOneWay = true;
            UseByEffector();
            Sync();

            Assert.IsTrue(_terrain.CanStep(19.7f, 0f, 1, 0.05f), "walks onto it");
            Assert.IsTrue(_terrain.CanStep(7.5f, 0f, 1, 0.05f), "not a wall");
            Assert.IsTrue(_terrain.SightClear(5f, 12f, 0f), "does not block sight");
        }

        [Test]
        public void SightClear_AWallBetween_IsFalse()
        {
            Block("Wall", 12f, 0f, 13f, 3f);
            Sync();

            Assert.IsFalse(_terrain.SightClear(10f, 15f, 0f));
            Assert.IsFalse(_terrain.SightClear(15f, 10f, 0f));
            Assert.IsTrue(_terrain.SightClear(1f, 11f, 0f));
        }

        [Test]
        public void ThePlayersBody_AndEnemyBodies_NeverBlock()
        {
            // Arrange: the player (kinematic body) and an enemy-sized RollThroughBody block between.
            GameObject player = Block("Player", 14f, 0f, 14.6f, 1.6f);
            player.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
            Block("Enemy body", 12f, 0f, 12.8f, 1.8f).AddComponent<RollThroughBody>();
            Sync();

            Assert.IsTrue(_terrain.SightClear(10f, 16f, 0f));
            Assert.IsTrue(_terrain.CanStep(11.7f, 0f, 1, 0.05f));
        }

        private GameObject Block(string name, float xMin, float yMin, float xMax, float yMax)
        {
            var go = new GameObject(name);
            go.transform.position = new Vector3((xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f, 0f);
            go.AddComponent<BoxCollider2D>().size = new Vector2(xMax - xMin, yMax - yMin);
            _objects.Add(go);
            return go;
        }

        private void UseByEffector()
        {
            foreach (GameObject go in _objects)
                if (go.TryGetComponent(out PlatformEffector2D _)) go.GetComponent<BoxCollider2D>().usedByEffector = true;
        }

        private static void Sync() => Physics2D.SyncTransforms();
    }
}
