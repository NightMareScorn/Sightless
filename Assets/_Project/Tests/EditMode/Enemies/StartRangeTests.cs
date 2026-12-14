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
    /// DEV-25 D, E: the real enemy components on a fake clock, their Unity callbacks run frame by frame (by reflection).
    /// A Saber or Spearman plans a combo (and asks for a turn) only with the player in its reach; the Dart Thrower only
    /// within 10 u in a straight line, also onto another floor.
    /// </summary>
    public class StartRangeTests
    {
        private const double FRAME = 1.0 / 60.0;
        private const double WATCH_SECONDS = 12.0;
        private const string DATA = "Assets/_Project/Data/";

        private readonly List<GameObject> _objects = new List<GameObject>();
        private FakeClock _clock;
        private CombatDirector _director;
        private GameObject _player;

        [SetUp]
        public void SetUp()
        {
            _clock = new FakeClock(100.0);
            _player = Make("Player", 0f, 0f);
            _director = Make("Combat", 0f, 0f).AddComponent<CombatDirector>();
            Assign(_director, "judgementConfig", Load<CombatJudgementConfig>("Attacks/CombatJudgementConfig.asset"));
            Assign(_director, "player", _player.transform);
            _director.Initialize(_clock);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _objects) Object.DestroyImmediate(go);
            _objects.Clear();
        }

        [TestCase(6f, false)]
        [TestCase(-6f, false)]
        [TestCase(2f, true)]
        [TestCase(-2.6f, true)] // 2 + 0.4 + 0.3 = 2.7
        public void Saber_PlansACombo_OnlyWithThePlayerInItsReach(float playerX, bool attacks)
        {
            // Arrange
            SaberBandit saber = Saber(0f, 0f);
            _player.transform.position = new Vector3(playerX, 0f, 0f);

            // Act
            bool planned = WatchForCombo(saber);

            // Assert
            Assert.AreEqual(attacks, planned);
            Assert.AreEqual(attacks, _director.AttackTurns.IsEngaged(saber) || planned, "out of reach: asks for no turn");
        }

        [TestCase(3.5f, true)]  // 3 + 0.4 + 0.3 = 3.7
        [TestCase(4.5f, false)]
        public void Spearman_PlansACombo_OnlyWithThePlayerInItsReach(float playerX, bool attacks)
        {
            // Arrange
            Spearman spear = MakeEnemy<Spearman>("Spearman", 0f, 0f, "Attacks/Attack_Spear.asset",
                "Attacks/Rhythm_Spearman.asset", "Enemies/Enemy_Spearman.asset");
            _player.transform.position = new Vector3(playerX, 0f, 0f);

            // Act
            bool planned = WatchForCombo(spear);

            // Assert
            Assert.AreEqual(attacks, planned);
        }

        [Test]
        public void Saber_PlayerWalksIntoReach_ItAttacks()
        {
            // Arrange: far for a while, nothing planned.
            SaberBandit saber = Saber(0f, 0f);
            _player.transform.position = new Vector3(8f, 0f, 0f);
            Assert.IsFalse(WatchForCombo(saber), "too far");

            // Act
            _player.transform.position = new Vector3(2f, 0f, 0f);

            // Assert
            Assert.IsTrue(WatchForCombo(saber), "in reach now");
        }

        [TestCase(7f, true)]   // centres 9.3 u apart in a straight line
        [TestCase(9f, false)]  // 10.9 u, though |dx| is 9
        public void DartThrower_OnALedge_ThrowsWithin10UnitsInAStraightLine(float playerX, bool throws)
        {
            // Arrange: thrower on a ledge 6 u above the player's floor.
            DartThrower darts = MakeEnemy<DartThrower>("Dart Thrower", 0f, 6f, "Attacks/Attack_Darts.asset",
                "Attacks/Rhythm_DartThrower.asset", "Enemies/Enemy_DartThrower.asset");
            _player.transform.position = new Vector3(playerX, 0f, 0f);

            // Act
            bool planned = WatchForCombo(darts);

            // Assert
            Assert.AreEqual(throws, planned);
        }

        // ---------- harness ----------

        private SaberBandit Saber(float x, float y) => MakeEnemy<SaberBandit>("Saber Bandit", x, y,
            "Attacks/Attack_Saber.asset", "Attacks/Rhythm_SaberBandit.asset", "Enemies/Enemy_SaberBandit.asset");

        /// <summary>Runs frames for <see cref="WATCH_SECONDS"/>; true as soon as the enemy has a planned attack.</summary>
        private bool WatchForCombo(RhythmEnemy enemy)
        {
            for (int i = 0; i < WATCH_SECONDS / FRAME; i++)
            {
                _clock.Now += FRAME;
                Call(enemy, "Update");
                Call(_director, "Update");
                if (enemy.LiveAttackCount > 0) return true;
            }
            return false;
        }

        private GameObject Make(string name, float x, float y)
        {
            var go = new GameObject(name);
            go.transform.position = new Vector3(x, y, 0f);
            _objects.Add(go);
            return go;
        }

        private T MakeEnemy<T>(string name, float x, float y, string attack, string rhythm, string profile)
            where T : RhythmEnemy
        {
            T e = Make(name, x, y).AddComponent<T>();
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
    }
}
