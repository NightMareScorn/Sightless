using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Sightless.Dialogue;
using Sightless.Player;
using Sightless.World;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.Area1
{
    /// <summary>
    /// LD-02 spec C: the opening of Area 1. Black → light, the Master's three lines, the gate, then the controls; the gate
    /// stays open through a dream wake, and the lines do not play again.
    /// </summary>
    public class Area1IntroTests
    {
        private const double T = 50.0;
        private const double FADE = 1.0;   // Area1Intro default
        private const double GATE = 0.4;   // Area1Intro default
        private const double FRAME = 0.02; // the component's times are floats: one frame past them is surely past
        private const string GATE_ID = "ash_gate";

        private readonly List<Object> _objects = new List<Object>();
        private double _now;
        private DialogueRunner _runner;
        private PlayerHealth _health;
        private DreamLoop _loop;
        private CourtyardGate _gate;
        private LockDoor _door;
        private Area1Intro _intro;
        private NpcTalkDriver _master;

        [SetUp]
        public void SetUp()
        {
            _now = T;
            _health = Make("Player").AddComponent<PlayerHealth>();
            Assign(_health, "config", Load<PlayerHealthConfig>("Config/PlayerHealthConfig.asset"));
            Call(_health, "Awake");

            _runner = Make("Dialogue").AddComponent<DialogueRunner>();
            Assign(_runner, "database", Load<DialogueDatabase>("Dialogue/DialogueDatabase.asset"));
            Assign(_runner, "config", Load<DialogueConfig>("Config/DialogueConfig.asset"));
            Assign(_runner, "health", _health);
            _runner.SetClock(() => _now);
            Call(_runner, "Awake");
            Call(_runner, "OnEnable");

            Shrine ash = Make("Ash Shrine").AddComponent<Shrine>();
            ash.Configure("ash", "Ash Shrine", 0, ShrineKind.Ash);
            _loop = Make("Loop").AddComponent<DreamLoop>();
            _loop.SetShrines(new[] { ash });

            GameObject gate = Make("Gate");
            _door = gate.AddComponent<LockDoor>();
            _door.SetClosed(true);
            _gate = gate.AddComponent<CourtyardGate>();
            Assign(_gate, "loop", _loop);

            _intro = Make("Intro").AddComponent<Area1Intro>();
            Assign(_intro, "health", _health);
            Assign(_intro, "dialogue", _runner);
            Assign(_intro, "gate", _gate);
            Call(_intro, "OnEnable");

            _master = Make("Master").AddComponent<NpcTalkDriver>();
            Assign(_master, "runner", _runner);
        }

        [TearDown]
        public void TearDown()
        {
            Call(_intro, "OnDisable");
            Call(_runner, "OnDisable");
            foreach (Object o in _objects) Object.DestroyImmediate(o);
            _objects.Clear();
        }

        [Test]
        public void Timeline_FadesFromBlackToLight_OverOneSecond()
        {
            var t = new OpeningTimeline(FADE, GATE);

            Assert.AreEqual(1f, t.Darkness(T), "black before the first step");
            Assert.IsFalse(t.Step(T, false));
            Assert.AreEqual(0.5f, t.Darkness(T + 0.5), 1e-4f);
            Assert.IsTrue(t.Step(T + FADE, false));
            Assert.AreEqual(OpeningStage.Talking, t.Stage);
            Assert.AreEqual(0f, t.Darkness(T + FADE));
        }

        [Test]
        public void Timeline_OpensTheGateAfterTheLines_ThenGivesTheControlsBack()
        {
            var t = new OpeningTimeline(0.0, GATE);
            t.Step(T, false);

            Assert.IsFalse(t.Step(T + 20.0, true), "waits for the lines, however long");
            Assert.IsTrue(t.Step(T + 21.0, false));
            Assert.AreEqual(OpeningStage.GateOpen, t.Stage);
            Assert.IsTrue(t.LocksControls);
            Assert.IsFalse(t.Step(T + 21.0 + GATE * 0.5, false));
            Assert.IsTrue(t.Step(T + 21.0 + GATE, false));
            Assert.IsFalse(t.LocksControls);
        }

        [Test]
        public void Opening_PlaysTheThreeLines_WithTheMasterTalking_ControlsLockedThroughout()
        {
            Assert.IsTrue(_health.ControlsLocked, "locked in the dark");
            Assert.IsFalse(_master.ShouldTalk);
            Frame(0.0);
            Frame(FADE);

            foreach (string id in new[] { "H1-01", "H1-02", "H1-03" })
            {
                Assert.AreEqual(id, _runner.Sequence.Current.Id);
                Assert.IsTrue(_master.ShouldTalk);
                Assert.IsTrue(_health.ControlsLocked);
                Assert.IsFalse(_gate.IsOpen, "closed until the last line is read");
                ReadLine();
            }

            Assert.IsFalse(_master.ShouldTalk);
            Assert.IsTrue(_gate.IsOpen);
            Assert.IsFalse(_door.GetComponent<BoxCollider2D>().enabled);
            Assert.IsTrue(_health.ControlsLocked, "the gate opens first");
            Frame(GATE + FRAME);
            Assert.IsFalse(_health.ControlsLocked);
        }

        [Test]
        public void DreamWake_AfterTheOpening_KeepsTheGateOpen_AndPlaysNoLine()
        {
            PlayOpening();

            _loop.WakeReset();
            Call(_gate, "Start");
            Frame(1.0);

            Assert.IsTrue(_loop.State.IsDoorOpen(GATE_ID));
            Assert.IsTrue(_gate.IsOpen);
            Assert.IsNull(_runner.Sequence.Current);
            Assert.IsFalse(_health.ControlsLocked);
        }

        [Test]
        public void AnInterruptedDialogue_StillOpensTheGate()
        {
            Frame(0.0);
            Frame(FADE);

            _runner.StopAll();
            Frame(FRAME);

            Assert.IsTrue(_gate.IsOpen);
        }

        private void PlayOpening()
        {
            Frame(0.0);
            Frame(FADE);
            for (int i = 0; i < 3; i++) ReadLine();
            Frame(GATE + FRAME);
            Assert.AreEqual(OpeningStage.Done, _intro.Timeline.Stage);
        }

        /// <summary>E to show the whole line, E again for the next one.</summary>
        private void ReadLine()
        {
            Frame(0.5);
            _runner.PressAdvance(_now);
            Frame(0.5);
            _runner.PressAdvance(_now);
            Frame(FRAME);
        }

        private void Frame(double seconds)
        {
            _now += seconds;
            _runner.Step(_now, false, 0f);
            _intro.Step(_now);
        }

        private GameObject Make(string name)
        {
            var go = new GameObject(name);
            _objects.Add(go);
            return go;
        }

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>("Assets/_Project/Data/" + path);
            Assert.IsNotNull(asset, path);
            return asset;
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
