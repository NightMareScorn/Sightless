using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Sightless.CameraRig;
using Sightless.Combat;
using Sightless.Enemies;
using Sightless.Tests.Combat;
using Sightless.World;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.Enemies
{
    /// <summary>
    /// DEV-08 spec D (GDD 2.7, decided 09/12/2026), with the real enemy components on a fake clock: when the player dies
    /// every pending enemy attack is cancelled without a judgement and the turn is given back; enemies keep their health;
    /// no enemy plays a new Tell 1 before the hold ends (respawn + 1.5 s); a room reset brings every enemy back at full
    /// health where it started.
    /// </summary>
    public class PlayerDeathEnemyTests
    {
        private const double FRAME = 1.0 / 60.0;
        private const double HOLD = 2.5; // 1.0 s death + 1.5 s
        private const float SABER_X = -1.8f;
        private const float SPEAR_X = 2.5f;
        private const string DATA = "Assets/_Project/Data/";

        private readonly List<GameObject> _objects = new List<GameObject>();
        private FakeClock _clock;
        private CombatDirector _director;
        private SaberBandit _saber;
        private Spearman _spear;
        private int _judged;

        [SetUp]
        public void SetUp()
        {
            _clock = new FakeClock(100.0);
            GameObject player = Make("Player", 0f);
            _director = Make("Combat", 0f).AddComponent<CombatDirector>();
            Assign(_director, "judgementConfig", Load<CombatJudgementConfig>("Attacks/CombatJudgementConfig.asset"));
            Assign(_director, "player", player.transform);
            _director.Initialize(_clock);
            _judged = 0;
            _director.Judged += r => _judged++;
            _saber = MakeEnemy<SaberBandit>("Saber Bandit", SABER_X, "Attacks/Attack_Saber.asset",
                "Attacks/Rhythm_SaberBandit.asset", "Enemies/Enemy_SaberBandit.asset");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _objects) Object.DestroyImmediate(go);
            _objects.Clear();
        }

        [Test]
        public void Death_CancelsPendingAttacks_NothingIsJudged()
        {
            RunUntilPlanned(_saber);
            int judgedBefore = _judged;

            Die();
            for (int i = 0; i < 60; i++) Frame();

            Assert.AreEqual(0, _saber.LiveAttackCount);
            Assert.AreEqual(0, _director.Resolver.PendingAttacks.Count);
            Assert.AreEqual(judgedBefore, _judged, "a cancelled attack is never judged");
        }

        [Test]
        public void Death_GivesTheTurnBack()
        {
            AddSpear();
            RhythmEnemy attacker = RunUntilAnyPlanned();

            Die();

            Assert.IsNull(_director.AttackTurns.Holder, $"{attacker.name} gave its turn back");
        }

        [Test]
        public void Death_EnemiesKeepTheirHealth()
        {
            _saber.Health.TakeDamage(15);

            Die();

            Assert.AreEqual(_saber.Health.Max - 15, _saber.Health.Current);
        }

        [Test]
        public void NoNewTell1_BeforeTheHoldEnds_OneEnemy() => NoTell1BeforeHold();

        [Test]
        public void NoNewTell1_BeforeTheHoldEnds_TwoEnemiesTakingTurns()
        {
            AddSpear();
            NoTell1BeforeHold();
        }

        private void NoTell1BeforeHold()
        {
            RunUntilAnyPlanned();
            double held = Die();

            RhythmEnemy next = null;
            double tell1 = double.NaN;
            for (int i = 0; i < 60 * 12 && next == null; i++)
            {
                Frame();
                foreach (RhythmEnemy e in Enemies())
                {
                    if (e.LiveAttackCount == 0) continue;
                    next = e;
                    IncomingAttack a = LiveAttack(e, 0);
                    tell1 = a.ActiveTime - a.LeadTime;
                }
            }
            Assert.IsNotNull(next, "the turns go on after the hold");
            Assert.GreaterOrEqual(tell1, held - 1e-9, "no Tell 1 before respawn + 1.5 s");
        }

        [Test]
        public void RoomReset_BringsEveryEnemyBack_FullHealth_WhereItStarted()
        {
            AddSpear();
            Room room = MakeRoom(_saber, _spear);
            _saber.Health.TakeDamage(15);
            _saber.transform.position = new Vector3(-4f, 0f, 0f);
            _spear.Health.TakeDamage(_spear.Health.Max);
            Call(_spear, "Die"); // killed in combat: inactive, reported to the room

            room.ResetRoom(_director);
            if (!Application.isPlaying) Call(_spear, "OnEnable"); // edit mode: SetActive does not call it

            Assert.AreEqual(_saber.Health.Max, _saber.Health.Current);
            Assert.AreEqual(SABER_X, _saber.transform.position.x, 1e-5f);
            Assert.IsTrue(_spear.gameObject.activeSelf);
            Assert.AreEqual(_spear.Health.Max, _spear.Health.Current);
            Assert.AreEqual(0, _director.AttackTurns.EngagedCount, "the turns start over");
        }

        [Test]
        public void RoomReset_LeavesAnEnemySwitchedOffByHand()
        {
            AddSpear();
            Room room = MakeRoom(_saber, _spear);
            _spear.gameObject.SetActive(false); // sandbox key 2

            room.ResetRoom(_director);

            Assert.IsFalse(_spear.gameObject.activeSelf);
        }

        // ---------- harness ----------

        private double Die()
        {
            double held = _clock.Now + HOLD;
            _director.HoldNewCombosUntil(held);
            _director.CancelEnemyAttacks();
            return held;
        }

        private IEnumerable<RhythmEnemy> Enemies()
        {
            yield return _saber;
            if (_spear != null) yield return _spear;
        }

        private void AddSpear() =>
            _spear = MakeEnemy<Spearman>("Spearman", SPEAR_X, "Attacks/Attack_Spear.asset",
                "Attacks/Rhythm_Spearman.asset", "Enemies/Enemy_Spearman.asset");

        private void RunUntilPlanned(RhythmEnemy e)
        {
            for (int i = 0; i < 60 * 20 && e.LiveAttackCount == 0; i++) Frame();
            Assert.Greater(e.LiveAttackCount, 0, $"{e.name} never planned");
        }

        private RhythmEnemy RunUntilAnyPlanned()
        {
            for (int i = 0; i < 60 * 20; i++)
            {
                Frame();
                foreach (RhythmEnemy e in Enemies())
                    if (e.LiveAttackCount > 0) return e;
            }
            Assert.Fail("no enemy planned");
            return null;
        }

        private void Frame()
        {
            _clock.Now += FRAME;
            foreach (RhythmEnemy e in Enemies())
                if (e.gameObject.activeSelf) Call(e, "Update");
            Call(_director, "Update");
        }

        private Room MakeRoom(params RhythmEnemy[] enemies)
        {
            GameObject go = Make("Room", 0f);
            go.AddComponent<CameraRoom>();
            var room = go.AddComponent<Room>();
            var so = new SerializedObject(room);
            SerializedProperty list = so.FindProperty("enemies");
            list.arraySize = enemies.Length;
            for (int i = 0; i < enemies.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = enemies[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            Call(room, "Awake");
            Call(room, "OnEnable");
            return room;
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
