using System.Collections.Generic;
using NUnit.Framework;
using Sightless.World;
using UnityEngine;

namespace Sightless.Tests.World
{
    /// <summary>
    /// DEV-14 spec C, Q6 (GDD 5.4): a shortcut door opens only from its open side and for good; the locked side rattles
    /// only while pushed, at most once every 1.5 s; the loop keeps it open after waking.
    /// </summary>
    public class ShortcutDoorTests
    {
        private static readonly Rect DOOR = new Rect(9.5f, 0f, 1f, 3f); // x 9.5–10.5, floor y 0
        private const float FEET = 0f;

        private static Rect BodyRightOf(float gap) => new Rect(10.5f + gap, 0f, 0.6f, 1.6f);
        private static Rect BodyLeftOf(float gap) => new Rect(9.5f - gap - 0.6f, 0f, 0.6f, 1.6f);

        private readonly List<Object> _objects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _objects) if (o != null) Object.DestroyImmediate(o);
            _objects.Clear();
        }

        [Test]
        public void FeetAgainstTheOpenSide_OpensIt_WithoutAKey()
        {
            var m = new ShortcutDoorModel(DoorSide.Right);

            Assert.AreEqual(DoorContact.Open, m.Step(DOOR, BodyRightOf(0.1f), FEET, 0f, 0.0));
            Assert.IsTrue(m.IsOpen);
        }

        [Test]
        public void FartherThanPointSix_OrOnAnotherFloor_DoesNothing()
        {
            var m = new ShortcutDoorModel(DoorSide.Right);

            Assert.AreEqual(DoorContact.None, m.Step(DOOR, BodyRightOf(0.7f), FEET, 0f, 0.0));
            Assert.AreEqual(DoorContact.None, m.Step(DOOR, BodyRightOf(0.1f), 3f, 0f, 0.0), "standing above it");
            Assert.IsFalse(m.IsOpen);
        }

        [Test]
        public void TheLockedSide_NeverOpens_AndRattlesOnlyWhilePushed()
        {
            var m = new ShortcutDoorModel(DoorSide.Right);

            Assert.AreEqual(DoorContact.None, m.Step(DOOR, BodyLeftOf(0.05f), FEET, 0f, 0.0), "standing still");
            Assert.AreEqual(DoorContact.None, m.Step(DOOR, BodyLeftOf(0.05f), FEET, -1f, 0.1), "walking away");
            Assert.AreEqual(DoorContact.LockedRattle, m.Step(DOOR, BodyLeftOf(0.05f), FEET, 1f, 0.2));
            Assert.IsFalse(m.IsOpen);
        }

        [Test]
        public void Rattle_AtMostOncePerOneAndAHalfSeconds()
        {
            var m = new ShortcutDoorModel(DoorSide.Right);

            Assert.AreEqual(DoorContact.LockedRattle, m.Step(DOOR, BodyLeftOf(0f), FEET, 1f, 10.0));
            Assert.AreEqual(DoorContact.None, m.Step(DOOR, BodyLeftOf(0f), FEET, 1f, 11.49));
            Assert.AreEqual(DoorContact.LockedRattle, m.Step(DOOR, BodyLeftOf(0f), FEET, 1f, 11.5));
        }

        [Test]
        public void OnceOpen_ItNeverClosesOrRattles()
        {
            var m = new ShortcutDoorModel(DoorSide.Right);
            m.Step(DOOR, BodyRightOf(0f), FEET, 0f, 0.0);

            Assert.AreEqual(DoorContact.None, m.Step(DOOR, BodyLeftOf(0f), FEET, 1f, 5.0));
            Assert.AreEqual(DoorContact.None, m.Step(DOOR, BodyRightOf(0f), FEET, 0f, 6.0));
            Assert.IsTrue(m.IsOpen);
        }

        [Test]
        public void ALeftOpeningDoor_OpensFromTheLeftOnly()
        {
            var m = new ShortcutDoorModel(DoorSide.Left);

            Assert.AreEqual(DoorContact.None, m.Step(DOOR, BodyRightOf(0f), FEET, 0f, 0.0));
            Assert.AreEqual(DoorContact.Open, m.Step(DOOR, BodyLeftOf(0f), FEET, 0f, 0.0));
        }

        [Test]
        public void Component_OpenedDoor_DropsItsCollider_AndTheLoopKeepsItOpenAfterWaking()
        {
            var loop = new GameObject("Loop").AddComponent<DreamLoop>();
            _objects.Add(loop.gameObject);
            var go = new GameObject("Door");
            _objects.Add(go);
            go.transform.position = new Vector3(10f, 0f, 0f);
            go.AddComponent<BoxCollider2D>();
            ShortcutDoor door = go.AddComponent<ShortcutDoor>();
            var so = new UnityEditor.SerializedObject(door);
            so.FindProperty("loop").objectReferenceValue = loop;
            so.ApplyModifiedPropertiesWithoutUndo();
            door.Configure("door_r4_r11", DoorSide.Right);

            Assert.IsTrue(go.GetComponent<BoxCollider2D>().enabled, "closed: solid");
            door.Touch(BodyRightOf(0.1f), FEET, 0f, 0.0);
            loop.State.Wake();

            Assert.IsTrue(door.IsOpen);
            Assert.IsFalse(go.GetComponent<BoxCollider2D>().enabled);
            Assert.IsTrue(loop.State.IsDoorOpen("door_r4_r11"));
        }
    }
}
