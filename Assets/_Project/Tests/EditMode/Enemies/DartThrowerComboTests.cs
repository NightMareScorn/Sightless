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
    /// DEV-28 (GDD 2.4, 5.6; Q3, Q11): the Dart Thrower with the real attack, profile and director. Its combo of throws is
    /// answered by Parry; each Perfect reflects that throw's volley (15 on arrival), only the last throw staggers, three
    /// reflected volleys kill it; a Partial knocks the volley down without sending it back.
    /// </summary>
    public class DartThrowerComboTests
    {
        private const double FRAME = 1.0 / 60.0;
        private const string DATA = "Assets/_Project/Data/";

        private readonly List<GameObject> _objects = new List<GameObject>();
        private FakeClock _clock;
        private CombatDirector _director;
        private DartThrower _thrower;
        private EnemyRhythm _rhythm;
        private int _staggers;

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _objects) Object.DestroyImmediate(go);
            _objects.Clear();
            if (_rhythm != null) Object.DestroyImmediate(_rhythm);
        }

        [Test]
        public void TwoThrows_BothPerfect_EachDeals15_OnlyTheLastStaggers()
        {
            // Arrange
            Build(2);
            IncomingAttack first = LiveAttack(0), second = LiveAttack(1);

            // Act 1: Perfect on throw 1, then let its darts arrive.
            PerfectOn(first);
            RunUntil(first.ActiveTime + 0.55);

            // Assert 1
            Assert.AreEqual(25, _thrower.Health.Current, "15 from the first volley");
            Assert.AreEqual(0, _staggers, "throw 1 is not the last: no Stagger");
            Assert.IsFalse(second.IsResolved, "the combo goes on");

            // Act 2
            PerfectOn(second);
            RunUntil(second.ActiveTime + 0.55);

            // Assert 2
            Assert.AreEqual(10, _thrower.Health.Current);
            Assert.AreEqual(1, _staggers, "the last throw staggers");
            Assert.IsTrue(_thrower.IsStaggered);
        }

        [Test]
        public void ThreeThrows_AllPerfect_KillIt()
        {
            Build(3);
            var throws = new[] { LiveAttack(0), LiveAttack(1), LiveAttack(2) };

            foreach (IncomingAttack a in throws) PerfectOn(a);
            RunUntil(throws[2].ActiveTime + 0.6);

            Assert.IsTrue(_thrower.Health.IsDead);
            Assert.IsFalse(_thrower.gameObject.activeSelf);
        }

        [Test]
        public void Partial_KnocksTheVolleyDown_SendsNothingBack()
        {
            Build(1);
            IncomingAttack a = LiveAttack(0);
            _director.Resolver.ForceNextPartial = true;

            JudgementRecord r = PerfectOn(a);
            RunUntil(a.ActiveTime + 0.6);

            Assert.AreEqual(CombatResult.Partial, r.Result);
            Assert.AreEqual(40, _thrower.Health.Current);
            Assert.IsFalse(_thrower.Reflections.IsActive);
            Assert.AreEqual(VulnerabilityState.Opening, _thrower.Vulnerability.StateAt(a.ActiveTime + 0.1),
                "Partial on the last throw opens it");
        }

        [Test]
        public void NoNewCombo_WhileAVolleyFlies()
        {
            Build(1);
            IncomingAttack a = LiveAttack(0);

            PerfectOn(a);

            Assert.IsTrue(_thrower.Reflections.IsActive);
            Assert.IsFalse((bool)typeof(DartThrower).GetProperty("CanStartCombo", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(_thrower));
        }

        // ---------- harness ----------

        private void Build(int hits)
        {
            _clock = new FakeClock(100.0);
            GameObject player = Make("Player", 0f);
            _director = Make("Combat", 0f).AddComponent<CombatDirector>();
            Assign(_director, "judgementConfig", Load<CombatJudgementConfig>("Attacks/CombatJudgementConfig.asset"));
            Assign(_director, "player", player.transform);
            _director.Initialize(_clock);
            _director.EnemyStaggered += _ => _staggers++;
            _rhythm = TestRhythms.Pattern(Load<EnemyRhythm>("Attacks/Rhythm_DartThrower.asset"), 0.6f, hits);
            _thrower = Make("Dart Thrower", -8f).AddComponent<DartThrower>();
            Assign(_thrower, "attack", Load<AttackDefinition>("Attacks/Attack_Darts.asset"));
            Assign(_thrower, "rhythm", _rhythm);
            Assign(_thrower, "profile", Load<EnemyCombatProfile>("Enemies/Enemy_DartThrower.asset"));
            Assign(_thrower, "combat", _director);
            Call(_thrower, "Awake");
            Call(_thrower, "OnEnable");
            Call(_thrower, "Start");
            for (int i = 0; i < 60 * 20 && _thrower.LiveAttackCount == 0; i++) Frame();
            Assert.AreEqual(hits, _thrower.LiveAttackCount);
        }

        private JudgementRecord PerfectOn(IncomingAttack a)
        {
            RunUntil(a.ActiveTime - FRAME);
            _clock.Now = a.ActiveTime;
            return _director.Resolver.Submit(CombatResponse.Parry, CombatSide.Left, a.ActiveTime);
        }

        private void RunUntil(double t)
        {
            while (_clock.Now + FRAME <= t) Frame();
        }

        private IncomingAttack LiveAttack(int i) => _thrower.LiveAttackAt(i);

        private void Frame()
        {
            _clock.Now += FRAME;
            if (_thrower.isActiveAndEnabled) Call(_thrower, "Update");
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
    }
}
