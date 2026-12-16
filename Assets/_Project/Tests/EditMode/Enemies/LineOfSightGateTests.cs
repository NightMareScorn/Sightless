using System.Collections.Generic;
using NUnit.Framework;
using Sightless.Combat;
using Sightless.Enemies;
using Sightless.Player;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.Enemies
{
    /// <summary>LD-02 (plan Q3): a Dart Thrower starts no attack through a wall or a floor; one-way platforms let it throw.</summary>
    public class LineOfSightGateTests
    {
        private readonly List<GameObject> _objects = new List<GameObject>();
        private Transform _player;
        private LineOfSightGate _gate;

        [SetUp]
        public void SetUp()
        {
            GameObject player = Make("Player", 8f, 0f);
            _player = player.transform;
            var box = player.AddComponent<BoxCollider2D>();
            box.size = new Vector2(0.6f, 1.6f);
            box.offset = new Vector2(0f, 0.8f);
            player.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;

            CombatDirector combat = Make("Combat", 0f, -50f).AddComponent<CombatDirector>();
            Assign(combat, "player", _player);
            DartThrower thrower = Make("Dart", 0f, 0f).AddComponent<DartThrower>();
            Assign(thrower, "combat", combat);
            _gate = thrower.gameObject.AddComponent<LineOfSightGate>();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _objects) Object.DestroyImmediate(go);
            _objects.Clear();
        }

        [Test]
        public void NothingBetween_MayAttack_ThePlayersOwnBodyDoesNotCount()
        {
            Physics2D.SyncTransforms();
            Assert.IsTrue(_gate.MayStartAttack);
        }

        [Test]
        public void AWallBetween_MayNotAttack_UntilThePlayerIsAroundIt()
        {
            Block(4f, 1f, 1f, 4f);
            Physics2D.SyncTransforms();
            Assert.IsFalse(_gate.MayStartAttack);

            _player.position = new Vector3(2f, 0f, 0f);
            Physics2D.SyncTransforms();
            Assert.IsTrue(_gate.MayStartAttack);
        }

        [Test]
        public void AFloorBetween_MayNotAttack()
        {
            Block(4f, -1f, 12f, 1f);
            _player.position = new Vector3(4f, -5f, 0f);
            Physics2D.SyncTransforms();

            Assert.IsFalse(_gate.MayStartAttack);
        }

        [Test]
        public void AOneWayPlatform_OrAnEnemyBody_DoesNotBlock()
        {
            GameObject beam = Block(4f, 1f, 2f, 2f);
            beam.AddComponent<PlatformEffector2D>().useOneWay = true;
            beam.GetComponent<BoxCollider2D>().usedByEffector = true;
            Block(6f, 1f, 1f, 2f).AddComponent<RollThroughBody>();
            Physics2D.SyncTransforms();

            Assert.IsTrue(_gate.MayStartAttack);
        }

        private GameObject Block(float x, float y, float width, float height)
        {
            GameObject go = Make("Block", x, y);
            go.AddComponent<BoxCollider2D>().size = new Vector2(width, height);
            return go;
        }

        private GameObject Make(string name, float x, float y)
        {
            var go = new GameObject(name);
            go.transform.position = new Vector3(x, y, 0f);
            _objects.Add(go);
            return go;
        }

        private static void Assign(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
