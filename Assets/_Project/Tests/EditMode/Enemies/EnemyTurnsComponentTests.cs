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
    /// DEV-07 V2 (playtest 4, K4 ✗): the real <see cref="SaberBandit"/> and <see cref="Spearman"/> components with a
    /// <see cref="CombatDirector"/> on a fake clock, their Unity callbacks run frame by frame (by reflection: edit mode does
    /// not call them). A Perfect on hit 1 of the Saber's first turn of a double turn ends that turn only: the block is
    /// kept, and the next turn is still the Saber's, after its Stagger.
    /// </summary>
    public class EnemyTurnsComponentTests
    {
        private const double FRAME = 1.0 / 60.0;
        private const double STAGGER = 1.0;
        private const double GAP = 0.8;
        private const double EPS = 1e-6;
        private const float SABER_X = -1.8f;
        private const float SPEAR_X = 2.5f;
        private const float DARTS_X = -8f;
        private const string DATA = "Assets/_Project/Data/";

        private readonly List<GameObject> _objects = new List<GameObject>();
        private FakeClock _clock;
        private CombatDirector _director;
        private SaberBandit _saber;
        private Spearman _spear;
        private DartThrower _darts;
        private EnemyRhythm _twoSlashes; // DEV-28: the real rhythm draws 1–3 hits; these tests need two

        [SetUp]
        public void SetUp()
        {
            _clock = new FakeClock(100.0);
            GameObject player = Make("Player", 0f);

            _director = Make("Combat", 0f).AddComponent<CombatDirector>();
            Assign(_director, "judgementConfig", Load<CombatJudgementConfig>("Attacks/CombatJudgementConfig.asset"));
            Assign(_director, "player", player.transform);
            _director.Initialize(_clock);

            _saber = MakeEnemy<SaberBandit>("Saber Bandit", SABER_X, "Attacks/Attack_Saber.asset",
                "Attacks/Rhythm_SaberBandit.asset", "Enemies/Enemy_SaberBandit.asset");
            _twoSlashes = TestRhythms.Pattern(Load<EnemyRhythm>("Attacks/Rhythm_SaberBandit.asset"), 0.5f, 2);
            Assign(_saber, "rhythm", _twoSlashes);
            Call(_saber, "Start"); // the rhythm again, with two slashes
            _spear = MakeEnemy<Spearman>("Spearman", SPEAR_X, "Attacks/Attack_Spear.asset",
                "Attacks/Rhythm_Spearman.asset", "Enemies/Enemy_Spearman.asset");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _objects) Object.DestroyImmediate(go);
            _objects.Clear();
            Object.DestroyImmediate(_twoSlashes);
        }

        [Test]
        public void PerfectOnHit1OfTheSabersFirstOfTwoTurns_NextTurnIsStillTheSabers_AfterTheStagger() =>
            PerfectOnHit1OfTheSabersDoubleTurn_KeepsItsSecondTurn();

        [Test]
        public void ThreeEnemies_PerfectOnHit1OfTheSabersFirstOfTwoTurns_NextTurnIsStillTheSabers()
        {
            _darts = MakeEnemy<DartThrower>("Dart Thrower", DARTS_X, "Attacks/Attack_Darts.asset",
                "Attacks/Rhythm_DartThrower.asset", "Enemies/Enemy_DartThrower.asset");
            PerfectOnHit1OfTheSabersDoubleTurn_KeepsItsSecondTurn();
        }

        private void PerfectOnHit1OfTheSabersDoubleTurn_KeepsItsSecondTurn()
        {
            // Arrange: frames until the Saber plans the first of its two turns in a block.
            AttackTokenScheduler turns = _director.AttackTurns;
            bool found = false;
            for (int i = 0; i < 60 * 120 && !found; i++)
            {
                int before = _saber.LiveAttackCount;
                Frame();
                found = before == 0 && _saber.LiveAttackCount > 0 && turns.DecidesTurns
                        && turns.BlockPosition < turns.Block.Count && ReferenceEquals(turns.Block[turns.BlockPosition], _saber);
            }
            Assert.IsTrue(found, "the Saber never starts a double turn");
            Assert.AreEqual(2, _saber.LiveAttackCount, "a two-slash combo");
            double hit1 = LiveAttack(_saber, 0).ActiveTime;
            while (_clock.Now + FRAME < hit1) Frame();

            // Act: Parry Perfect on hit 1, facing the Saber.
            _clock.Now = hit1;
            JudgementRecord r = _director.Resolver.Submit(CombatResponse.Parry, CombatSide.Left, hit1);
            Assert.AreEqual(CombatResult.Perfect, r.Result, r.ToString());
            Assert.IsTrue(_saber.IsStaggered);
            Assert.AreSame(_saber, turns.NextInBlock, "the block is kept: " + BlockText(turns));

            // Assert: the next combo planned is the Saber's, after its Stagger and the gap.
            RhythmEnemy next = null;
            double nextTell1 = double.NaN;
            for (int i = 0; i < 60 * 8 && next == null; i++)
            {
                int saberBefore = _saber.LiveAttackCount, spearBefore = _spear.LiveAttackCount;
                int dartsBefore = _darts != null ? _darts.LiveAttackCount : 0;
                Frame();
                if (_saber.LiveAttackCount > saberBefore) next = _saber;
                else if (_spear.LiveAttackCount > spearBefore) next = _spear;
                else if (_darts != null && _darts.LiveAttackCount > dartsBefore) next = _darts;
                if (next != null) nextTell1 = LiveAttack(next, 0).ActiveTime - LiveAttack(next, 0).LeadTime;
            }
            Assert.AreSame(_saber, next, $"the block said Saber Saber: its second turn is kept ({BlockText(turns)})");
            Assert.AreEqual(hit1 + STAGGER + GAP, nextTell1, FRAME + EPS, "Tell 1 = end of the Stagger + the gap");
        }

        // ---------- harness ----------

        private static string BlockText(AttackTokenScheduler turns)
        {
            var names = new List<string>();
            foreach (object e in turns.Block) names.Add(((IStrikeTarget)e).DisplayName);
            return string.Join(" ", names) + " -> " + turns.BlockPosition;
        }

        private void Frame()
        {
            _clock.Now += FRAME;
            Call(_saber, "Update");
            Call(_spear, "Update");
            if (_darts != null) Call(_darts, "Update");
            Call(_director, "Update");
        }

        private GameObject Make(string name, float x)
        {
            var go = new GameObject(name);
            go.transform.position = new Vector3(x, 0f, 0f);
            _objects.Add(go);
            return go;
        }

        private T MakeEnemy<T>(string name, float x, string attack, string rhythm, string profile) where T : RhythmEnemy
        {
            T e = Make(name, x).AddComponent<T>();
            Assign(e, "attack", Load<AttackDefinition>(attack));
            Assign(e, "rhythm", Load<EnemyRhythm>(rhythm));
            Assign(e, "profile", Load<EnemyCombatProfile>(profile));
            Assign(e, "combat", _director);
            Call(e, "Awake");
            Call(e, "OnEnable");
            Call(e, "Start");
            return e;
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

        private static IncomingAttack LiveAttack(RhythmEnemy e, int index)
        {
            object live = typeof(RhythmEnemy).GetField("_live", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(e);
            return (IncomingAttack)live.GetType().GetMethod("AttackAt").Invoke(live, new object[] { index });
        }
    }
}
