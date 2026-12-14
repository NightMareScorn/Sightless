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
    /// DEV-25: a real <see cref="SaberBandit"/> with an <see cref="EnemyAi"/> on a real floor collider, a
    /// <see cref="CombatDirector"/> on a fake clock, frame by frame (AI first, then the enemy, as in the game).
    /// </summary>
    public class EnemyAiComponentTests
    {
        private const float DT = 1f / 60f;
        private const float START_X = 10f;
        private const string DATA = "Assets/_Project/Data/";

        private readonly List<GameObject> _objects = new List<GameObject>();
        private FakeClock _clock;
        private CombatDirector _director;
        private GameObject _player;
        private SaberBandit _saber;
        private EnemyAi _ai;

        [SetUp]
        public void SetUp()
        {
            _clock = new FakeClock(100.0);
            GameObject floor = Make("Floor", 20f, -0.5f);
            floor.AddComponent<BoxCollider2D>().size = new Vector2(40f, 1f); // x 0–40, top at y 0
            Physics2D.SyncTransforms();

            _player = Make("Player", 40f, 0f);
            _director = Make("Combat", 0f, 0f).AddComponent<CombatDirector>();
            Assign(_director, "judgementConfig", Load<CombatJudgementConfig>("Attacks/CombatJudgementConfig.asset"));
            Assign(_director, "player", _player.transform);
            _director.Initialize(_clock);

            GameObject go = Make("Saber Bandit", START_X, 0f);
            _saber = go.AddComponent<SaberBandit>();
            _ai = go.AddComponent<EnemyAi>();
            Assign(_saber, "attack", Load<AttackDefinition>("Attacks/Attack_Saber.asset"));
            Assign(_saber, "rhythm", Load<EnemyRhythm>("Attacks/Rhythm_SaberBandit.asset"));
            Assign(_saber, "profile", Load<EnemyCombatProfile>("Enemies/Enemy_SaberBandit.asset"));
            Assign(_saber, "combat", _director);
            Assign(_ai, "enemy", _saber);
            var so = new SerializedObject(_ai);
            so.FindProperty("patrolMinX").floatValue = START_X;
            so.FindProperty("patrolMaxX").floatValue = 16f;
            so.FindProperty("startFacing").intValue = 1;
            so.FindProperty("logStates").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            Call(_ai, "Awake");
            Call(_ai, "OnEnable");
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

        [Test]
        public void PlayerFarAway_ItPatrols_FacingTheWayItWalks_AndNeverAttacks()
        {
            // Arrange: the player 30 u behind it.
            PlacePlayer(-20f, 0f);

            // Act
            bool attacked = Run(3f);

            // Assert
            Assert.IsFalse(attacked);
            Assert.AreEqual(START_X + 4.5f, _saber.transform.position.x, 0.05f);
            Assert.AreEqual(1, _saber.FacingDirection, "walks right, the player is left");
            Assert.AreEqual(EnemyAiState.Patrol, _ai.State);
        }

        [Test]
        public void PlayerWithin8Units_ItWalksUp_ThenAttacks_FromItsReach()
        {
            // Arrange
            PlacePlayer(17f, 0f);

            // Act
            bool attacked = Run(12f);

            // Assert
            Assert.IsTrue(attacked);
            float gap = 17f - _saber.transform.position.x;
            Assert.LessOrEqual(gap, 2.7f, "in reach when it planned");
            Assert.Greater(gap, 2f);
        }

        [Test]
        public void Attacking_StandsStill_UntilTheRecoveryAfterItsLastHit()
        {
            // Arrange: a combo planned.
            PlacePlayer(17f, 0f);
            Assert.IsTrue(Run(12f));
            float x = _saber.transform.position.x;
            double end = _saber.LastPlannedActiveTime + 0.5;

            // Act: the player steps back (still seen); the combo plays out.
            PlacePlayer(19f, 0f);
            while (_clock.Now < end - DT) Frame();
            float during = _saber.transform.position.x;
            Run(0.5f, stopOnAttack: false);

            // Assert
            Assert.AreEqual(x, during, 1e-4f, "still during the combo and its Recovery");
            Assert.AreEqual(EnemyAiState.Chase, _ai.State);
            Assert.Greater(_saber.transform.position.x, x, "follows afterwards");
        }

        [Test]
        public void Held_StandsStill()
        {
            PlacePlayer(17f, 0f);
            _saber.SetHeld(true);

            bool attacked = Run(3f);

            Assert.IsFalse(attacked);
            Assert.AreEqual(START_X, _saber.transform.position.x, 1e-4f);
        }

        [Test]
        public void PlayerOnTheFloorAbove_InReachAlongX_IsNotAttacked()
        {
            // Arrange: 2 u along x but standing 3 u higher (another floor).
            PlacePlayer(12f, 3f);

            // Act
            bool attacked = Run(8f);

            // Assert
            Assert.IsFalse(attacked);
            Assert.IsFalse(_ai.MayStartAttack);
        }

        [Test]
        public void ResetToStart_BackToPatrolWhereItStarted()
        {
            PlacePlayer(17f, 0f);
            Run(1f, stopOnAttack: false);
            Assert.AreEqual(EnemyAiState.Chase, _ai.State);

            _saber.ResetToStart(new Vector3(START_X, 0f, 0f));

            Assert.AreEqual(EnemyAiState.Patrol, _ai.State);
            Assert.AreEqual(START_X, _ai.Model.X, 1e-4f);
            Assert.IsFalse(_ai.MayStartAttack);
        }

        [Test]
        public void WithoutAnAi_TheSameSaber_AttacksWhenThePlayerIsInReach()
        {
            // The Prologue and the Combat Sandbox: no EnemyAi, the gate is absent.
            Object.DestroyImmediate(_ai);
            Call(_saber, "Awake");
            PlacePlayer(START_X + 2f, 0f);

            bool attacked = false;
            for (int i = 0; i < 12 / DT && !attacked; i++)
            {
                _clock.Now += DT;
                Call(_saber, "Update");
                attacked = _saber.LiveAttackCount > 0;
            }

            Assert.IsTrue(attacked);
            Assert.AreEqual(START_X, _saber.transform.position.x, 1e-4f, "it never moves");
        }

        // ---------- harness ----------

        private void PlacePlayer(float x, float y) => _player.transform.position = new Vector3(x, y, 0f);

        private void Frame()
        {
            _clock.Now += DT;
            _ai.Step(DT);
            Call(_saber, "Update");
            Call(_director, "Update");
        }

        /// <summary>Runs frames; true (and stops, unless told not to) once the Saber has a planned attack.</summary>
        private bool Run(float seconds, bool stopOnAttack = true)
        {
            bool attacked = false;
            for (int i = 0; i < Mathf.RoundToInt(seconds / DT); i++)
            {
                Frame();
                if (_saber.LiveAttackCount > 0)
                {
                    attacked = true;
                    if (stopOnAttack) return true;
                }
            }
            return attacked;
        }

        private GameObject Make(string name, float x, float y)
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
