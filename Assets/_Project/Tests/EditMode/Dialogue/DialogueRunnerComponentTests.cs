using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Sightless.Combat;
using Sightless.Dialogue;
using Sightless.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Sightless.Tests.Dialogue
{
    /// <summary>
    /// DEV-06 spec B–E with the real components and the committed database on a fake clock: a locking sequence locks the
    /// player's controls through <see cref="PlayerHealth"/> until it ends; a box takes E, a CALL alone does not; variables
    /// are filled; the weapon CALLs follow the Tell 1's response; blips: one per 2 counted characters, none for System,
    /// Elder's pitch around 0.8; an idle hint shows its line again with the icon.
    /// </summary>
    public class DialogueRunnerComponentTests
    {
        private const double T = 200.0;
        private const double FRAME = 1.0 / 60.0;
        private const string DB = "Assets/_Project/Data/Dialogue/DialogueDatabase.asset";
        private const string CONFIG = "Assets/_Project/Data/Config/DialogueConfig.asset";

        private readonly List<Object> _objects = new List<Object>();
        private double _now;
        private DialogueRunner _runner;
        private PlayerHealth _health;
        private TextBlipPlayer _blips;
        private DialogueDatabase _db;

        [SetUp]
        public void SetUp()
        {
            _now = T;
            _db = AssetDatabase.LoadAssetAtPath<DialogueDatabase>(DB);
            Assert.IsNotNull(_db, DB);
            var config = AssetDatabase.LoadAssetAtPath<DialogueConfig>(CONFIG);

            var player = new GameObject("Player");
            _objects.Add(player);
            var healthConfig = ScriptableObject.CreateInstance<PlayerHealthConfig>();
            _objects.Add(healthConfig);
            _health = player.AddComponent<PlayerHealth>();
            Assign(_health, "config", healthConfig);
            Call(_health, "Awake");
            Call(_health, "OnEnable");

            var go = new GameObject("Dialogue");
            _objects.Add(go);
            _blips = go.AddComponent<TextBlipPlayer>();
            Assign(_blips, "config", config);
            _blips.SetSeed(7);
            Call(_blips, "Awake");
            _runner = go.AddComponent<DialogueRunner>();
            Assign(_runner, "database", _db);
            Assign(_runner, "config", config);
            Assign(_runner, "health", _health);
            Assign(_runner, "blips", _blips);
            _runner.SetClock(() => _now);
            Call(_runner, "Awake");
            Call(_runner, "OnEnable");
            _runner.StopAll();
        }

        [TearDown]
        public void TearDown()
        {
            if (_runner != null) Call(_runner, "OnDisable");
            foreach (Object o in _objects) Object.DestroyImmediate(o);
            _objects.Clear();
        }

        private void Run(double seconds)
        {
            double end = _now + seconds;
            while (_now < end - 1e-9)
            {
                _now += FRAME;
                _runner.Step(_now, false, 0f);
            }
        }

        [Test]
        public void LineTyped_OnceWhenTheLastCharacterShows_AgainForTheNextLine()
        {
            var typed = new List<string>();
            _runner.LineTyped += l => typed.Add(l.Id);
            DialogueLine p701 = _db.Get("P7-01");
            double cps = _runner.Settings.charactersPerSecond;
            double typing = p701.Text.Length / cps;

            Assert.IsTrue(_runner.PlaySequence(new[] { "P7-01", "P7-05" }));
            Run(typing - 0.1);
            CollectionAssert.IsEmpty(typed, "still typing");
            Run(0.2);
            CollectionAssert.AreEqual(new[] { "P7-01" }, typed);
            Run(0.5);
            CollectionAssert.AreEqual(new[] { "P7-01" }, typed, "once per line");

            _runner.PressAdvance(_now); // on to P7-05
            Assert.AreEqual("P7-05", _runner.Sequence.Current.Id);
            _runner.PressAdvance(_now); // reveal it all at once
            _runner.Step(_now, false, 0f);

            CollectionAssert.AreEqual(new[] { "P7-01", "P7-05" }, typed, "revealed by E counts too");
        }

        [Test]
        public void LockingSequence_LocksControlsUntilItEnds()
        {
            int finished = 0;
            _runner.SequenceFinished += () => finished++;
            Assert.IsTrue(_runner.PlaySequence(new[] { "H1-01", "H1-02", "H1-03" }));
            Assert.IsTrue(_health.ControlsLocked);
            Assert.IsTrue(_runner.CapturesInteract);

            for (int i = 0; i < 3; i++)
            {
                Run(3.0);
                Assert.IsTrue(_health.ControlsLocked, $"line {i + 1} still up");
                _runner.PressAdvance(_now);
            }

            Assert.IsFalse(_health.ControlsLocked);
            Assert.IsFalse(_runner.CapturesInteract);
            Assert.AreEqual(1, finished);
        }

        [Test]
        public void CallAlone_NeitherLocksNorTakesInteract()
        {
            Assert.IsTrue(_runner.Play("P2-03"));
            Assert.AreEqual("Saber!", _runner.Call.Current.Text);
            Assert.IsFalse(_runner.CapturesInteract);
            Assert.IsFalse(_health.ControlsLocked);
            Run(1.05);
            Assert.IsNull(_runner.Call.Current);
        }

        [Test]
        public void CallDuringBox_BothShown()
        {
            _runner.Play("H1-04");
            _runner.PlayCall("P2-03");
            Assert.AreEqual("H1-04", _runner.Sequence.Current.Id);
            Assert.AreEqual("P2-03", _runner.Call.Current.Id);
        }

        [Test]
        public void Variables_Filled()
        {
            _runner.PlayCall("S2-01", new Dictionary<string, string> { ["weapon"] = "Spear", ["side"] = "right" });
            Assert.AreEqual("Spear — from the right!", _runner.Call.Current.Text);
        }

        [Test]
        public void Variables_Missing_LoggedNotThrown()
        {
            LogAssert.Expect(LogType.Error, new Regex(@"S2-01: no value for \{weapon\}, \{side\}"));
            Assert.IsTrue(_runner.PlayCall("S2-01"));
            Assert.AreEqual("{weapon} — from the {side}!", _runner.Call.Current.Text);
        }

        [Test]
        public void UnknownId_LoggedAndFalse()
        {
            LogAssert.Expect(LogType.Error, new Regex("no line 'Z9-99'"));
            Assert.IsFalse(_runner.Play("Z9-99"));
        }

        [Test]
        public void TypedLine_OneBlipPerTwoCountedCharacters()
        {
            _runner.Play("H1-03");
            int before = _blips.PlayedCount;
            Run(3.0);
            Assert.AreEqual(BlipRule.Count("Come. I will teach you to listen.", 2), _blips.PlayedCount - before);
            Assert.AreEqual(1.0f, _blips.LastPitch, 0.05f + 1e-5f, "Master around 1.0");
        }

        [Test]
        public void ElderBlips_PitchWithinFivePercentOfPointEight()
        {
            DialogueSpeaker elder = _db.Speaker(DialogueSpeakerId.Elder);
            AudioClip previous = null;
            for (int i = 0; i < 40; i++)
            {
                Assert.IsTrue(_blips.Play(elder));
                Assert.That(_blips.LastPitch, Is.InRange(0.76f - 1e-5f, 0.84f + 1e-5f));
                Assert.AreNotSame(previous, _blips.LastClip, "a / b never twice in a row");
                previous = _blips.LastClip;
            }
        }

        [Test]
        public void SystemLine_NoBlip()
        {
            Assert.IsFalse(_blips.Play(_db.Speaker(DialogueSpeakerId.System)));
            _runner.Play("V5-01");
            int before = _blips.PlayedCount;
            Run(3.0);
            Assert.AreEqual(before, _blips.PlayedCount);
        }

        [Test]
        public void Callouts_PickTheCallByAttack_NotByResponse()
        {
            // DEV-28: all three are answered by Parry, so only the attack's name tells them apart.
            var callouts = _runner.gameObject.AddComponent<CombatCallouts>();
            Assign(callouts, "runner", _runner);
            Assert.AreEqual("P2-03", callouts.IdFor("Saber"));
            Assert.AreEqual("P4-03", callouts.IdFor("Spear"));
            Assert.AreEqual("P5-03", callouts.IdFor("Darts"));
            Assert.IsNull(callouts.IdFor("Flute"));

            callouts.OnTell1(new Tell1Info(null, new AttackSpec("Spear", CombatResponse.Parry, 20), CombatSide.Right, 1.0));

            Assert.AreEqual("Spear!", _runner.Call.Current.Text);
            Assert.AreEqual("P4-03", callouts.LastLineId);
        }

        [Test]
        public void IdleHint_ShowsTheLineAgainWithIcon()
        {
            var hints = _runner.gameObject.AddComponent<DialogueHints>();
            Assign(hints, "runner", _runner);
            Call(hints, "OnEnable");
            _runner.Play("L0-04"); // Tap:idle10, lock = no: closes 2.5 s after it is complete
            DialogueLine line = _runner.Sequence.Current;

            for (int i = 0; i < 60 * 6; i++)
            {
                _now += FRAME;
                _runner.Step(_now, false, 0f);
                hints.Step(_now);
            }
            Assert.IsFalse(_runner.Sequence.IsActive, "closed by itself");
            Assert.IsFalse(hints.ShowsIcon(line));

            for (int i = 0; i < 60 * 5; i++)
            {
                _now += FRAME;
                _runner.Step(_now, false, 0f);
                hints.Step(_now);
            }
            Assert.AreEqual("L0-04", _runner.Sequence.Current?.Id, "shown again after 10 s standing still");
            Assert.IsFalse(_runner.IsLocking);
            Assert.IsTrue(hints.ShowsIcon(_runner.Sequence.Current));
            Call(hints, "OnDisable");
        }

        [Test]
        public void ShowLine_IgnoredWhileLocking()
        {
            _runner.PlaySequence(new[] { "H1-01" });
            _db.TryGet("L0-04", out DialogueLine tap);
            Assert.IsFalse(_runner.ShowLine(tap.AsUnlocked(DialogueMode.Talk)));
            Assert.AreEqual("H1-01", _runner.Sequence.Current.Id);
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
