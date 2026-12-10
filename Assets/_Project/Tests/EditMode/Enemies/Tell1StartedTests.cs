using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Sightless.Combat;
using Sightless.Enemies;
using Sightless.Tests.Combat;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.Enemies
{
    /// <summary>
    /// DEV-06 spec D: the announcer releases a Tell 1 when its start time comes, never a cancelled one, each once; a real
    /// enemy raises <see cref="CombatDirector.Tell1Started"/> in the first frame at or after the Tell 1 start (weapon, side,
    /// dsp time), not when it plans; a combo hold from <see cref="CombatDirector.AddComboHold"/> stops new combos until it
    /// is released.
    /// </summary>
    public class Tell1StartedTests
    {
        private const double FRAME = 1.0 / 60.0;
        private const string DATA = "Assets/_Project/Data/";

        private readonly List<GameObject> _objects = new List<GameObject>();
        private FakeClock _clock;
        private CombatDirector _director;
        private SaberBandit _saber;
        private readonly List<(Tell1Info info, double now)> _tell1s = new List<(Tell1Info, double)>();

        [SetUp]
        public void SetUp()
        {
            _clock = new FakeClock(100.0);
            GameObject player = Make("Player", 0f);
            _director = Make("Combat", 0f).AddComponent<CombatDirector>();
            Assign(_director, "judgementConfig", Load<CombatJudgementConfig>("Attacks/CombatJudgementConfig.asset"));
            Assign(_director, "player", player.transform);
            _director.Initialize(_clock);
            _tell1s.Clear();
            _director.Tell1Started += i => _tell1s.Add((i, _clock.Now));
            _saber = Make("Saber Bandit", -1.8f).AddComponent<SaberBandit>();
            Assign(_saber, "attack", Load<AttackDefinition>("Attacks/Attack_Saber.asset"));
            Assign(_saber, "rhythm", Load<EnemyRhythm>("Attacks/Rhythm_SaberBandit.asset"));
            Assign(_saber, "profile", Load<EnemyCombatProfile>("Enemies/Enemy_SaberBandit.asset"));
            Assign(_saber, "combat", _director);
            Call(_saber, "Awake");
            Call(_saber, "OnEnable");
            Call(_saber, "Start");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _objects) Object.DestroyImmediate(go);
            _objects.Clear();
        }

        // ---------- pure announcer ----------

        [Test]
        public void Announcer_ReleasesAtStartTime_EachOnce()
        {
            var a = new Tell1Announcer<string>();
            a.Add(10.0, "first");
            a.Add(10.5, "second");
            var due = new List<string>();

            a.TakeDue(9.99, due);
            CollectionAssert.IsEmpty(due);
            a.TakeDue(10.0, due);
            CollectionAssert.AreEqual(new[] { "first" }, due);
            a.TakeDue(10.2, due);
            CollectionAssert.AreEqual(new[] { "first" }, due, "released once");
            a.TakeDue(11.0, due);
            CollectionAssert.AreEqual(new[] { "first", "second" }, due);
            Assert.AreEqual(0, a.PendingCount);
        }

        [Test]
        public void Announcer_CancelledNeverReleased()
        {
            var a = new Tell1Announcer<string>();
            int key = a.Add(10.0, "cancelled");
            a.Add(10.1, "kept");
            Assert.IsTrue(a.Cancel(key));
            var due = new List<string>();
            a.TakeDue(20.0, due);
            CollectionAssert.AreEqual(new[] { "kept" }, due);
            Assert.IsFalse(a.Cancel(key));
        }

        [Test]
        public void Announcer_SeveralDueInOneFrame_EarliestFirst()
        {
            var a = new Tell1Announcer<string>();
            a.Add(10.3, "late");
            a.Add(10.1, "early");
            var due = new List<string>();
            a.TakeDue(11.0, due);
            CollectionAssert.AreEqual(new[] { "early", "late" }, due);
        }

        // ---------- real enemy ----------

        [Test]
        public void Enemy_RaisesTell1WhenItSounds_NotWhenPlanned()
        {
            RunUntilPlanned();
            IncomingAttack attack = LiveAttack(0);
            double tell1 = attack.ActiveTime - attack.LeadTime;
            Assert.Greater(tell1, _clock.Now + 1e-6, "planned ahead of its Tell 1");
            CollectionAssert.IsEmpty(_tell1s, "nothing at planning time");

            while (_clock.Now + FRAME < tell1 - 1e-9) Frame();
            CollectionAssert.IsEmpty(_tell1s, "nothing before the Tell 1 starts");
            Frame();
            Frame();

            Assert.AreEqual(1, _tell1s.Count);
            (Tell1Info info, double raisedAt) = _tell1s[0];
            Assert.GreaterOrEqual(raisedAt, tell1 - 1e-9);
            Assert.Less(raisedAt - tell1, FRAME + 1e-9, "at most one frame late");
            Assert.AreEqual(tell1, info.DspTime, 1e-9);
            Assert.AreEqual(CombatResponse.Parry, info.Spec.CorrectResponse);
            Assert.AreEqual(CombatSide.Left, info.Side);
            Assert.AreSame(_saber, info.Source);
        }

        [Test]
        public void Enemy_Tell1CancelledBeforeItSounds_NeverRaised()
        {
            RunUntilPlanned();
            _director.HoldNewCombosUntil(_clock.Now + 30.0);
            _director.CancelEnemyAttacks();
            for (int i = 0; i < 60 * 5; i++) Frame();
            CollectionAssert.IsEmpty(_tell1s);
        }

        [Test]
        public void ComboHold_NoPlanningWhileHeld_PlansOnceReleased()
        {
            bool held = true;
            System.Func<bool> hold = () => held;
            _director.AddComboHold(hold);
            Assert.IsFalse(_director.MayPlanCombo(_clock.Now, 0.5));
            for (int i = 0; i < 60 * 15; i++) Frame();
            Assert.AreEqual(0, _saber.LiveAttackCount, "held");
            CollectionAssert.IsEmpty(_tell1s);

            held = false;
            Assert.IsTrue(_director.MayPlanCombo(_clock.Now, 0.5));
            RunUntilPlanned();
            for (int i = 0; i < 60 * 3; i++) Frame();
            Assert.GreaterOrEqual(_tell1s.Count, 1, "attacks again after the release");
        }

        [Test]
        public void ComboHold_Removed_Released()
        {
            System.Func<bool> hold = () => true;
            _director.AddComboHold(hold);
            Assert.IsTrue(_director.IsComboHeld);
            _director.RemoveComboHold(hold);
            Assert.IsFalse(_director.IsComboHeld);
            Assert.IsTrue(_director.MayPlanCombo(_clock.Now, 0.5));
        }

        // ---------- harness ----------

        private void RunUntilPlanned()
        {
            for (int i = 0; i < 60 * 20 && _saber.LiveAttackCount == 0; i++) Frame();
            Assert.Greater(_saber.LiveAttackCount, 0, "never planned");
        }

        private void Frame()
        {
            _clock.Now += FRAME;
            Call(_saber, "Update");
            Call(_director, "Update");
        }

        private GameObject Make(string name, float x)
        {
            var go = new GameObject(name);
            go.transform.position = new Vector3(x, 0f, 0f);
            _objects.Add(go);
            return go;
        }

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(DATA + path);
            Assert.IsNotNull(asset, path);
            return asset;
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

        private IncomingAttack LiveAttack(int index)
        {
            object live = typeof(RhythmEnemy).GetField("_live", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_saber);
            return (IncomingAttack)live.GetType().GetMethod("AttackAt").Invoke(live, new object[] { index });
        }
    }
}
