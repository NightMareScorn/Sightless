using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Sightless.Enemies;
using Sightless.World;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.Area1
{
    /// <summary>LD-02 spec E: when the doors of the arena R10 close and open, and what the dream loop does to them.</summary>
    public class ArenaLockTests
    {
        private const float LEFT = 195f, RIGHT = 241f, FLOOR = 4f, MARGIN = 2f;
        private static readonly Rect ARENA = Rect.MinMaxRect(LEFT, FLOOR, RIGHT, 19f);
        private static readonly Vector2 INSIDE = new Vector2(210f, FLOOR);

        private readonly List<GameObject> _objects = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _objects) Object.DestroyImmediate(go);
            _objects.Clear();
        }

        // ---------- rules ----------

        [Test]
        public void StandingInside_WithEnemiesAlive_Locks()
        {
            ArenaLockModel m = Model();

            Assert.IsTrue(m.Step(INSIDE, true, false));
            Assert.AreEqual(ArenaLockState.Locked, m.State);
            Assert.IsTrue(m.DoorsClosed);
            Assert.IsFalse(m.Step(INSIDE, true, false), "nothing new on the next step");
        }

        [Test]
        public void InTheAir_DoesNotLock_UntilLanding()
        {
            ArenaLockModel m = Model();

            Assert.IsFalse(m.Step(new Vector2(200f, 7f), false, false));
            Assert.IsTrue(m.Step(new Vector2(203f, FLOOR), true, false));
        }

        [TestCase(LEFT + MARGIN - 0.1f, FLOOR, false)]
        [TestCase(LEFT + MARGIN, FLOOR, true)]
        [TestCase(RIGHT - MARGIN, FLOOR, true)]
        [TestCase(RIGHT - MARGIN + 0.1f, FLOOR, false)]
        [TestCase(210f, FLOOR - 1f, false)]
        [TestCase(210f, FLOOR - 0.02f, true)]
        public void Locks_OnlyOnTheFloor_AwayFromBothEnds(float x, float y, bool locks)
        {
            Assert.AreEqual(locks, Model().Step(new Vector2(x, y), true, false));
        }

        [Test]
        public void AllEnemiesDead_Opens_ForTheRestOfTheLoop()
        {
            ArenaLockModel m = Model();
            m.Step(INSIDE, true, false);

            Assert.IsTrue(m.Step(INSIDE, true, true));
            Assert.AreEqual(ArenaLockState.Cleared, m.State);
            Assert.IsFalse(m.Step(INSIDE, true, true), "walking in again does not lock");
            Assert.IsFalse(m.DoorsClosed);
        }

        [Test]
        public void LeavingWhileLocked_StaysLocked()
        {
            ArenaLockModel m = Model();
            m.Step(INSIDE, true, false);

            Assert.IsFalse(m.Step(new Vector2(228f, -4f), true, false), "dropped through the floor into R9");
            Assert.IsTrue(m.DoorsClosed);
        }

        [Test]
        public void AllKilledBeforeLocking_NeverLocks()
        {
            ArenaLockModel m = Model();

            m.Step(INSIDE, true, true);

            Assert.AreEqual(ArenaLockState.Cleared, m.State);
        }

        [Test]
        public void Reset_OpensTheDoors_AndLocksAgainOnEntering()
        {
            ArenaLockModel m = Model();
            m.Step(INSIDE, true, false);

            m.Reset();

            Assert.IsFalse(m.DoorsClosed);
            Assert.IsTrue(m.Step(INSIDE, true, false));
        }

        // ---------- component ----------

        [Test]
        public void ArenaLock_ClosesAndOpensItsDoors_WithTheEnemiesOfTheRoom()
        {
            // Arrange
            ArenaLock arena = MakeArena(out LockDoor left, out LockDoor right, out HashSet<RhythmEnemy> fallen,
                out SaberBandit enemy);
            Assert.IsFalse(left.IsClosed);

            // Act + assert: in
            arena.Step(INSIDE, true);
            Assert.IsTrue(left.IsClosed && right.IsClosed);
            Assert.IsTrue(left.GetComponent<BoxCollider2D>().enabled);

            // the only enemy dies
            fallen.Add(enemy);
            arena.Step(INSIDE, true);
            Assert.IsFalse(left.IsClosed || right.IsClosed);
            Assert.IsFalse(right.GetComponent<BoxCollider2D>().enabled);
        }

        [Test]
        public void ArenaLock_OnDreamReset_OpensTheDoors()
        {
            ArenaLock arena = MakeArena(out LockDoor left, out LockDoor right, out _, out _);
            arena.Step(INSIDE, true);

            arena.OnDreamReset();

            Assert.IsFalse(left.IsClosed || right.IsClosed);
            Assert.AreEqual(ArenaLockState.Waiting, arena.Model.State);
        }

        private static ArenaLockModel Model() => new ArenaLockModel(ARENA, MARGIN);

        private ArenaLock MakeArena(out LockDoor left, out LockDoor right, out HashSet<RhythmEnemy> fallen,
            out SaberBandit enemy)
        {
            left = Make("Left door").AddComponent<LockDoor>();
            right = Make("Right door").AddComponent<LockDoor>();
            enemy = Make("Saber").AddComponent<SaberBandit>();
            Room room = Make("R10").AddComponent<Room>();
            var so = new SerializedObject(room);
            so.FindProperty("enemies").arraySize = 1;
            so.FindProperty("enemies").GetArrayElementAtIndex(0).objectReferenceValue = enemy;
            so.ApplyModifiedPropertiesWithoutUndo();
            fallen = (HashSet<RhythmEnemy>)typeof(Room).GetField("_fallen", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(room);

            ArenaLock arena = Make("Arena").AddComponent<ArenaLock>();
            so = new SerializedObject(arena);
            so.FindProperty("room").objectReferenceValue = room;
            so.FindProperty("arena").rectValue = ARENA;
            so.FindProperty("doors").arraySize = 2;
            so.FindProperty("doors").GetArrayElementAtIndex(0).objectReferenceValue = left;
            so.FindProperty("doors").GetArrayElementAtIndex(1).objectReferenceValue = right;
            so.ApplyModifiedPropertiesWithoutUndo();
            return arena;
        }

        private GameObject Make(string name)
        {
            var go = new GameObject(name);
            _objects.Add(go);
            return go;
        }
    }
}
