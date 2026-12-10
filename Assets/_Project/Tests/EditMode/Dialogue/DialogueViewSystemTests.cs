using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Sightless.Dialogue;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Sightless.Tests.Dialogue
{
    /// <summary>
    /// LD-01 spec E beat 8 and Q21: a System line is white text in the middle of the screen (no box, no name) when the
    /// view has a system root; without one it stays in the box (DEV-06). P8-04 and P8-05 do not lock and play on their own.
    /// </summary>
    public class DialogueViewSystemTests
    {
        private const double T = 300.0;
        private const double FRAME = 1.0 / 60.0;
        private const string DB = "Assets/_Project/Data/Dialogue/DialogueDatabase.asset";
        private const string CONFIG = "Assets/_Project/Data/Config/DialogueConfig.asset";

        private readonly List<Object> _objects = new List<Object>();
        private double _now;
        private DialogueRunner _runner;
        private DialogueView _view;
        private GameObject _box;
        private GameObject _systemRoot;
        private Text _systemText;
        private Text _bodyText;

        [SetUp]
        public void SetUp()
        {
            _now = T;
            var go = new GameObject("Dialogue");
            _objects.Add(go);
            _runner = go.AddComponent<DialogueRunner>();
            Assign(_runner, "database", AssetDatabase.LoadAssetAtPath<DialogueDatabase>(DB));
            Assign(_runner, "config", AssetDatabase.LoadAssetAtPath<DialogueConfig>(CONFIG));
            _runner.SetClock(() => _now);
            Call(_runner, "Awake");
            _runner.StopAll();

            _box = Child(go, "Box");
            _bodyText = Child(_box, "Body").AddComponent<Text>();
            _systemRoot = Child(go, "System");
            _systemText = Child(_systemRoot, "Text").AddComponent<Text>();
            _systemRoot.SetActive(false);
            _view = go.AddComponent<DialogueView>();
            Assign(_view, "runner", _runner);
            Assign(_view, "box", _box);
            Assign(_view, "bodyText", _bodyText);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _objects) Object.DestroyImmediate(o);
            _objects.Clear();
        }

        [Test]
        public void SystemLine_WithSystemRoot_CentredText_NoBox()
        {
            Assign(_view, "systemRoot", _systemRoot);
            Assign(_view, "systemText", _systemText);

            _runner.Play("P8-04");
            Run(2.0);

            Assert.IsFalse(_box.activeSelf, "no box");
            Assert.IsTrue(_systemRoot.activeSelf);
            Assert.AreEqual("That night, the sect fell.", _systemText.text);
        }

        [Test]
        public void ElderLine_WithSystemRoot_StillInTheBox()
        {
            Assign(_view, "systemRoot", _systemRoot);
            Assign(_view, "systemText", _systemText);

            _runner.Play("P8-03");
            Run(0.5);

            Assert.IsTrue(_box.activeSelf);
            Assert.IsFalse(_systemRoot.activeSelf);
        }

        [Test]
        public void SystemLine_WithoutSystemRoot_InTheBoxAsBefore()
        {
            _runner.Play("P8-04");
            Run(2.0);

            Assert.IsTrue(_box.activeSelf);
            Assert.AreEqual("That night, the sect fell.", _bodyText.text);
        }

        [Test]
        public void P804_P805_DoNotLock()
        {
            var db = AssetDatabase.LoadAssetAtPath<DialogueDatabase>(DB);

            Assert.IsFalse(db.Get("P8-04").LocksControls);
            Assert.IsFalse(db.Get("P8-05").LocksControls);
            Assert.IsTrue(db.Get("P8-03").LocksControls, "P8-01 … P8-03 still wait for E");
        }

        [Test]
        public void P804_P805_PlayThroughWithoutE()
        {
            int finished = 0;
            _runner.SequenceFinished += () => finished++;

            _runner.PlaySequence(new[] { "P8-04", "P8-05" });
            Assert.IsFalse(_runner.IsLocking);
            Run(4.0);
            Assert.AreEqual("P8-05", _runner.Sequence.Current?.Id, "P8-04 closed by itself");
            Run(4.0);

            Assert.AreEqual(1, finished);
        }

        private void Run(double seconds)
        {
            double end = _now + seconds;
            while (_now < end - 1e-9)
            {
                _now += FRAME;
                _runner.Step(_now, false, 0f);
                Call(_view, "LateUpdate");
            }
        }

        private GameObject Child(GameObject parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent.transform, false);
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
            for (System.Type t = target.GetType(); t != null; t = t.BaseType)
            {
                MethodInfo m = t.GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
                                                   | BindingFlags.DeclaredOnly);
                if (m == null) continue;
                m.Invoke(target, null);
                return;
            }
        }
    }
}
