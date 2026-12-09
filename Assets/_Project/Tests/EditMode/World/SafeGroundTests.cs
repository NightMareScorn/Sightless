using System.Collections.Generic;
using NUnit.Framework;
using Sightless.CameraRig;
using Sightless.Player;
using Sightless.World;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.World
{
    /// <summary>
    /// DEV-08 spec E, F (GDD 2.6, 2.7): which SafeGround a pit or spikes send the player to, the rectangle tests of the
    /// zones, and the room tracker (entering a room forgets the SafeGround touched).
    /// </summary>
    public class SafeGroundTests
    {
        private static readonly Vector2 A = new Vector2(14f, 0f);
        private static readonly Vector2 B = new Vector2(22f, 0f);

        private readonly List<GameObject> _objects = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _objects) Object.DestroyImmediate(go);
            _objects.Clear();
        }

        [Test]
        public void Pick_TouchedLast_WinsOverNearest()
        {
            int i = SafeGroundPicker.Pick(new[] { A, B }, lastTouched: 0, fallPoint: new Vector2(21f, -4f));

            Assert.AreEqual(0, i);
        }

        [Test]
        public void Pick_NoneTouched_NearestToTheFall()
        {
            int i = SafeGroundPicker.Pick(new[] { A, B }, lastTouched: -1, fallPoint: new Vector2(21f, -4f));

            Assert.AreEqual(1, i);
        }

        [Test]
        public void Pick_NoPoints_IsMinusOne()
        {
            Assert.AreEqual(-1, SafeGroundPicker.Pick(new Vector2[0], -1, Vector2.zero));
        }

        [Test]
        public void Overlap_Inside_IsTrue()
        {
            Assert.IsTrue(ZoneOverlap.Overlaps(new Rect(0f, 0f, 1f, 2f), new Rect(0.5f, -1f, 2f, 1.5f)));
        }

        [Test]
        public void Overlap_TouchingEdgeOnly_IsFalse()
        {
            Assert.IsFalse(ZoneOverlap.Overlaps(new Rect(0f, 0f, 1f, 2f), new Rect(1f, 0f, 2f, 2f)));
        }

        [Test]
        public void Overlap_Apart_IsFalse()
        {
            Assert.IsFalse(ZoneOverlap.Overlaps(new Rect(0f, 0f, 1f, 2f), new Rect(3f, 0f, 1f, 1f)));
        }

        [Test]
        public void Body_IsTheColliderBoxAroundTheFeet()
        {
            Rect r = ZoneOverlap.Body(new Vector2(2f, 1f), new Vector2(0f, 0.8f), new Vector2(0.6f, 1.6f));

            Assert.AreEqual(1.7f, r.xMin, 1e-5f);
            Assert.AreEqual(1f, r.yMin, 1e-5f);
            Assert.AreEqual(2.6f, r.yMax, 1e-5f);
        }

        [Test]
        public void Tracker_SafePoint_TouchedLast_ThenForgottenInANewRoom()
        {
            Room one = MakeRoom("Room 1", new Vector2(15f, 2f), A, B);
            Room two = MakeRoom("Room 2", new Vector2(45f, 2f));
            RoomTracker tracker = Make("Tracker").AddComponent<RoomTracker>();
            tracker.SetRooms(new[] { one, two });

            tracker.UpdateRoom(new Vector2(14f, 0f));
            tracker.NoteTouched(0);
            Assert.AreEqual(A, tracker.SafePointFor(new Vector2(21f, -4f)), "touched last");

            tracker.UpdateRoom(new Vector2(40f, 0f));
            Assert.AreEqual(-1, tracker.LastTouchedSafeGround, "a new room forgets it");
            Assert.AreEqual(two.EntryPoint, tracker.SafePointFor(new Vector2(41f, -4f)), "no SafeGround: the door");
        }

        [Test]
        public void Sensor_TouchingSafeGround_MarksIt_AndSpikesRaiseHazard()
        {
            Room room = MakeRoom("Room", new Vector2(15f, 2f), A, B);
            GameObject spikes = Make("Spikes", 18f);
            spikes.transform.SetParent(room.transform, true);
            var zone = spikes.AddComponent<HazardZone>();
            Set(zone, "kind", (int)HazardKind.Spikes);
            RoomTracker tracker = Make("Tracker").AddComponent<RoomTracker>();
            tracker.SetRooms(new[] { room });
            GameObject player = Make("Player", B.x);
            var sensor = player.AddComponent<PlayerHazardSensor>();
            Assign(sensor, "tracker", tracker);
            var touched = new List<HazardKind>();
            sensor.HazardTouched += (k, feet) => touched.Add(k);

            sensor.Sense();
            Assert.AreEqual(1, tracker.LastTouchedSafeGround);
            Assert.IsEmpty(touched);

            player.transform.position = new Vector3(18f, 0f, 0f);
            sensor.Sense();
            CollectionAssert.AreEqual(new[] { HazardKind.Spikes }, touched);
        }

        private Room MakeRoom(string name, Vector2 center, params Vector2[] safePoints)
        {
            GameObject go = Make(name, center.x, center.y);
            var cam = go.AddComponent<CameraRoom>();
            var so = new SerializedObject(cam);
            so.FindProperty("size").vector2Value = new Vector2(30f, 12f);
            so.ApplyModifiedPropertiesWithoutUndo();
            var room = go.AddComponent<Room>();
            foreach (Vector2 p in safePoints)
            {
                GameObject s = Make("SafeGround", p.x, p.y);
                s.transform.SetParent(go.transform, true);
                s.AddComponent<SafeGround>();
            }
            return room;
        }

        private GameObject Make(string name, float x = 0f, float y = 0f)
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

        private static void Set(Object target, string field, int enumIndex)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).enumValueIndex = enumIndex;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
