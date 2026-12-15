using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Sightless.Audio;
using Sightless.Player;
using Sightless.World;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.World
{
    /// <summary>
    /// DEV-14 spec D (GDD 2.6, 5.4): the teapot raises Tea to 3 for good and gives one charge now; it is taken once and does
    /// not come back after waking; its boiling is full within 3 u, silent from 14 u, on the side it is.
    /// </summary>
    public class TeapotTests
    {
        private readonly List<Object> _objects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _objects) if (o != null) Object.DestroyImmediate(o);
            _objects.Clear();
        }

        [Test]
        public void Upgrade_FullTea_BecomesThreeOfThree()
        {
            var m = new PlayerHealthModel(100, 2);

            TeaUpgrade.Apply(m);

            Assert.AreEqual(3, m.MaxTeaCharges);
            Assert.AreEqual(3, m.TeaCharges);
        }

        [Test]
        public void Upgrade_NoTeaLeft_GivesOneOfThree()
        {
            var m = new PlayerHealthModel(100, 2);
            m.SetTeaCharges(0);

            TeaUpgrade.Apply(m);

            Assert.AreEqual(3, m.MaxTeaCharges);
            Assert.AreEqual(1, m.TeaCharges);
        }

        [Test]
        public void AfterTheUpgrade_ARefillGivesThree_AndChargesNeverExceedIt()
        {
            var m = new PlayerHealthModel(100, 2);
            TeaUpgrade.Apply(m);
            m.SetTeaCharges(0);

            m.RefillAll();
            m.SetTeaCharges(7);

            Assert.AreEqual(3, m.TeaCharges);
        }

        [Test]
        public void Volume_FullWithinThree_SilentFromFourteen()
        {
            Assert.AreEqual(1f, PresenceLoopMath.Volume(2.9f, 3f, 14f), 1e-5f);
            Assert.AreEqual(1f, PresenceLoopMath.Volume(3f, 3f, 14f), 1e-5f);
            Assert.Less(PresenceLoopMath.Volume(8f, 3f, 14f), 1f);
            Assert.Greater(PresenceLoopMath.Volume(8f, 3f, 14f), 0f);
            Assert.Greater(PresenceLoopMath.Volume(6f, 3f, 14f), PresenceLoopMath.Volume(10f, 3f, 14f), "louder when nearer");
            Assert.AreEqual(0f, PresenceLoopMath.Volume(14f, 3f, 14f));
            Assert.AreEqual(0f, PresenceLoopMath.Volume(20f, 3f, 14f));
        }

        [Test]
        public void Pan_IsOnTheSideOfTheTeapot_AndCentredOnIt()
        {
            SpatialAudioSettings s = SpatialAudioSettings.GddDefault;

            Assert.Less(PresenceLoopMath.Pan(-6f, s), -0.5f, "left");
            Assert.Greater(PresenceLoopMath.Pan(6f, s), 0.5f, "right");
            Assert.AreEqual(0f, PresenceLoopMath.Pan(0f, s), 1e-5f, "standing on it");
            Assert.Greater(PresenceLoopMath.Pan(-6f, s, swapStereo: true), 0.5f, "swapped stereo");
        }

        [Test]
        public void Teapot_TakenOnce_RaisesTea_AndStaysTakenAfterWaking()
        {
            // Arrange
            DreamLoop loop = Make("Loop", 0f).AddComponent<DreamLoop>();
            GameObject player = Make("Player", 0f);
            var config = ScriptableObject.CreateInstance<PlayerHealthConfig>();
            _objects.Add(config);
            var health = player.AddComponent<PlayerHealth>();
            Assign(health, "config", config);
            Call(health, "Awake");
            Teapot pot = Make("Teapot", 20f).AddComponent<Teapot>();
            pot.Configure("teapot_r7");
            Assign(pot, "loop", loop);
            Assign(pot, "health", health);
            var body = new Rect(19.8f, 0f, 0.6f, 1.6f);

            // Act
            bool first = pot.TryTake(body);
            pot.gameObject.SetActive(true); // as if something switched it on again
            bool second = pot.TryTake(body);
            loop.State.Wake();

            // Assert
            Assert.IsTrue(first);
            Assert.IsFalse(second, "taken once");
            Assert.AreEqual(3, health.Model.MaxTeaCharges);
            Assert.AreEqual(3, health.Model.TeaCharges);
            Assert.IsTrue(pot.IsTaken, "does not come back after waking");
        }

        [Test]
        public void Teapot_OutsideItsZone_IsNotTaken()
        {
            GameObject player = Make("Player", 0f);
            var config = ScriptableObject.CreateInstance<PlayerHealthConfig>();
            _objects.Add(config);
            var health = player.AddComponent<PlayerHealth>();
            Assign(health, "config", config);
            Call(health, "Awake");
            Teapot pot = Make("Teapot", 20f).AddComponent<Teapot>();
            Assign(pot, "health", health);

            Assert.IsFalse(pot.TryTake(new Rect(21f, 0f, 0.6f, 1.6f)));
            Assert.AreEqual(2, health.Model.MaxTeaCharges);
        }

        // ---------- harness ----------

        private GameObject Make(string name, float x)
        {
            var go = new GameObject(name);
            go.transform.position = new Vector3(x, 0f, 0f);
            _objects.Add(go);
            return go;
        }

        private static void Assign(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            Assert.IsNotNull(p, field);
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Call(object target, string method)
        {
            MethodInfo m = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            m?.Invoke(target, null);
        }
    }
}
