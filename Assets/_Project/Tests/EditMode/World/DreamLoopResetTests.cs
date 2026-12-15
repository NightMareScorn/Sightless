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

namespace Sightless.Tests.World
{
    /// <summary>
    /// DEV-14 spec A (GDD 2.7): waking resets the whole area in place: every enemy of every room, dead or alive, back
    /// where it started at full health; turns and pending attacks dropped; Shrines forgotten but the Ash Shrine; doors and
    /// teapots kept; the listed resettables reset.
    /// </summary>
    public class DreamLoopResetTests
    {
        private const double T = 100.0;
        private const string DATA = "Assets/_Project/Data/";
        private static readonly AttackSpec SABER = new AttackSpec("Saber", CombatResponse.Parry, 20);

        private readonly List<Object> _objects = new List<Object>();
        private FakeClock _clock;
        private CombatDirector _director;
        private SaberBandit _a, _b;
        private Room _roomA, _roomB;
        private RoomTracker _tracker;
        private DreamLoop _loop;

        private sealed class Resettable : IDreamResettable
        {
            public int Count;
            public void OnDreamReset() => Count++;
        }

        [SetUp]
        public void SetUp()
        {
            _clock = new FakeClock(T);
            GameObject player = Make("Player", 0f);
            _director = Make("Combat", 0f).AddComponent<CombatDirector>();
            Assign(_director, "judgementConfig", Load<CombatJudgementConfig>("Attacks/CombatJudgementConfig.asset"));
            Assign(_director, "player", player.transform);
            _director.Initialize(_clock);

            _a = Saber("Saber A", 5f);
            _b = Saber("Saber B", 45f);
            _roomA = MakeRoom("Room A", 10f, _a);
            _roomB = MakeRoom("Room B", 50f, _b);
            _tracker = Make("Tracker", 0f).AddComponent<RoomTracker>();
            _tracker.SetRooms(new[] { _roomA, _roomB });

            Shrine ash = Make("Ash Shrine", -20f).AddComponent<Shrine>();
            ash.Configure("ash", "Ash Shrine", 0, ShrineKind.Ash);
            _loop = Make("Dream Loop", 0f).AddComponent<DreamLoop>();
            Assign(_loop, "rooms", _tracker);
            Assign(_loop, "combat", _director);
            _loop.SetShrines(new[] { ash });
            Call(_loop, "Awake");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _objects) if (o != null) Object.DestroyImmediate(o);
            _objects.Clear();
        }

        [Test]
        public void WakeReset_BringsBackEveryEnemyOfEveryRoom_DeadOrAlive_AtTheirStart_FullHealth()
        {
            // Arrange: A killed, B hurt and moved.
            KillByDamage(_a);
            Assert.IsFalse(_a.gameObject.activeSelf, "A is dead");
            _b.Health.TakeDamage(10);
            _b.transform.position = new Vector3(40f, 0f, 0f);

            // Act
            _loop.WakeReset();

            // Assert (in Edit mode Unity does not call OnEnable on SetActive: do what Play mode does)
            Assert.IsTrue(_a.gameObject.activeSelf, "A lives again");
            Call(_a, "OnEnable");
            Assert.AreEqual(_a.Health.Max, _a.Health.Current);
            Assert.AreEqual(5f, _a.transform.position.x, 1e-5f);
            Assert.AreEqual(_b.Health.Max, _b.Health.Current);
            Assert.AreEqual(45f, _b.transform.position.x, 1e-5f, "B back where it started, though not in the player's room");
        }

        [Test]
        public void WakeReset_DropsPendingAttacks()
        {
            _director.Resolver.RegisterAttack(SABER, CombatSide.Left, T + 0.5);

            _loop.WakeReset();

            Assert.AreEqual(0, _director.Resolver.PendingAttacks.Count);
        }

        [Test]
        public void WakeReset_StartsANewLoop_ShrinesForgottenButAsh_DoorsAndTeapotsKept()
        {
            _loop.State.TouchShrine("courtyard");
            _loop.State.OpenDoor("door");
            _loop.State.TakeTeapot("teapot");

            _loop.WakeReset();

            Assert.IsFalse(_loop.State.IsShrineTouched("courtyard"));
            Assert.IsTrue(_loop.State.IsShrineTouched("ash"));
            Assert.IsTrue(_loop.State.IsDoorOpen("door"));
            Assert.IsTrue(_loop.State.IsTeapotTaken("teapot"));
            Assert.AreEqual(1, _loop.State.WakeCount);
        }

        [Test]
        public void WakeReset_ResetsTheAddedResettables()
        {
            var r = new Resettable();
            _loop.AddResettable(r);

            _loop.WakeReset();

            Assert.AreEqual(1, r.Count);
        }

        [Test]
        public void TryGetWakePoint_GivesTheAshShrinesStandPoint()
        {
            Assert.IsTrue(_loop.TryGetWakePoint(out Vector2 feet));
            Assert.AreEqual(new Vector2(-20f, 0f), feet);
        }

        // ---------- harness ----------

        private void KillByDamage(SaberBandit s)
        {
            MethodInfo m = typeof(RhythmEnemy).GetMethod("TakeDirectDamage", BindingFlags.Instance | BindingFlags.NonPublic);
            m.Invoke(s, new object[] { 100 });
        }

        private SaberBandit Saber(string name, float x)
        {
            SaberBandit s = Make(name, x).AddComponent<SaberBandit>();
            Assign(s, "attack", Load<AttackDefinition>("Attacks/Attack_Saber.asset"));
            Assign(s, "rhythm", Load<EnemyRhythm>("Attacks/Rhythm_SaberBandit.asset"));
            Assign(s, "profile", Load<EnemyCombatProfile>("Enemies/Enemy_SaberBandit.asset"));
            Assign(s, "combat", _director);
            Call(s, "Awake");
            Call(s, "OnEnable");
            Call(s, "Start");
            return s;
        }

        private Room MakeRoom(string name, float x, RhythmEnemy enemy)
        {
            GameObject go = Make(name, x, 2f);
            Set(go.AddComponent<CameraRoom>(), "size", new Vector2(30f, 12f));
            Room room = go.AddComponent<Room>();
            var so = new SerializedObject(room);
            so.FindProperty("enemies").arraySize = 1;
            so.FindProperty("enemies").GetArrayElementAtIndex(0).objectReferenceValue = enemy;
            so.ApplyModifiedPropertiesWithoutUndo();
            Call(room, "Awake");
            Call(room, "OnEnable");
            return room;
        }

        private GameObject Make(string name, float x, float y = 0f)
        {
            var go = new GameObject(name);
            go.transform.position = new Vector3(x, y, 0f);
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

        private static void Set(Object target, string field, Vector2 value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).vector2Value = value;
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
