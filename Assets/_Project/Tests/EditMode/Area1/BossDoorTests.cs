using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Sightless.Player;
using Sightless.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Sightless.Tests.Area1
{
    /// <summary>LD-02 spec F: the temporary boss door. E only in its zone; black over 0.6 s, then the line and R.</summary>
    public class BossDoorTests
    {
        private const double T = 10.0;
        private const double FADE = 0.6; // BossDoor default
        private const double FRAME = 0.02;

        private readonly List<GameObject> _objects = new List<GameObject>();
        private GameObject _player;
        private PlayerHealth _health;
        private SpriteRenderer _prompt;
        private Text _message;
        private BossDoor _door;

        [SetUp]
        public void SetUp()
        {
            _player = Make("Player");
            var box = _player.AddComponent<BoxCollider2D>();
            box.size = new Vector2(0.6f, 1.6f);
            box.offset = new Vector2(0f, 0.8f);
            _health = _player.AddComponent<PlayerHealth>();
            Assign(_health, "config", AssetDatabase.LoadAssetAtPath<PlayerHealthConfig>(
                "Assets/_Project/Data/Config/PlayerHealthConfig.asset"));
            Call(_health, "Awake");
            PlayerHazardSensor sensor = _player.GetComponent<PlayerHazardSensor>();
            if (sensor == null) sensor = _player.AddComponent<PlayerHazardSensor>();
            Assign(sensor, "body", box);

            _prompt = Make("Prompt").AddComponent<SpriteRenderer>();
            _message = Make("Message").AddComponent<Text>();
            _door = Make("Boss door").AddComponent<BossDoor>();
            Assign(_door, "health", _health);
            Assign(_door, "sensor", sensor);
            Assign(_door, "prompt", _prompt);
            Assign(_door, "message", _message);
            Call(_door, "OnEnable");
        }

        [TearDown]
        public void TearDown()
        {
            Call(_door, "OnDisable");
            foreach (GameObject go in _objects) Object.DestroyImmediate(go);
            _objects.Clear();
        }

        [Test]
        public void AwayFromTheDoor_NoPrompt_AndEDoesNothing()
        {
            Put(5f);
            _door.Step(T);

            Assert.IsFalse(_prompt.enabled);
            Assert.IsFalse(_door.Enter(T));
            Assert.AreEqual(0f, _door.DarknessAt(T));
        }

        [Test]
        public void AtTheDoor_EDarkensTheScreen_LocksTheControls_ThenShowsTheLine()
        {
            Put(0.5f);
            _door.Step(T);
            Assert.IsTrue(_prompt.enabled);

            Assert.IsTrue(_door.Enter(T));
            Assert.IsTrue(_health.ControlsLocked);
            Assert.AreEqual(0.5f, _door.DarknessAt(T + FADE * 0.5), 1e-3f);
            _door.Step(T + FADE * 0.5);
            Assert.IsFalse(_message.enabled || _prompt.enabled);

            _door.Step(T + FADE + FRAME);
            Assert.IsTrue(_door.IsWaitingForRestart);
            Assert.IsTrue(_message.enabled);
            StringAssert.Contains("DEV-15", _message.text);
            Assert.AreEqual(1f, _door.DarknessAt(T + 60.0), "stays black");
            Assert.IsFalse(_door.Enter(T + 1.0), "only once");
        }

        private void Put(float x)
        {
            _player.transform.position = new Vector3(x, 0f, 0f);
            Physics2D.SyncTransforms();
        }

        private GameObject Make(string name)
        {
            var go = new GameObject(name);
            _objects.Add(go);
            return go;
        }

        private static void Assign(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Call(object target, string method) => target.GetType()
            .GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
    }
}
