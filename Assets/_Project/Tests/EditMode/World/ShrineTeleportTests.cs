using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Sightless.Combat;
using Sightless.Input;
using Sightless.Player;
using Sightless.Tests.Combat;
using Sightless.UI;
using Sightless.World;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.World
{
    /// <summary>
    /// DEV-14 spec B, Q3, Q8 (GDD 5.3): choosing a Shrine in the menu moves the Disciple to its stand point on the black
    /// screen, locked and invulnerable throughout, pending attacks dropped; "(here)" just closes; Esc does not pause.
    /// </summary>
    public class ShrineTeleportTests
    {
        private const string DATA = "Assets/_Project/Data/";
        private readonly List<Object> _objects = new List<Object>();
        private FakeClock _clock;
        private CombatDirector _director;
        private PlayerHealth _health;
        private GameObject _player;
        private DreamLoop _loop;
        private ShrineTeleporter _teleporter;
        private ShrineMenuView _menu;
        private Shrine _ash, _courtyard;
        private double _real;

        [SetUp]
        public void SetUp()
        {
            _clock = new FakeClock(100.0);
            _player = Make("Player", 0f);
            _director = Make("Combat", 0f).AddComponent<CombatDirector>();
            Assign(_director, "judgementConfig", AssetDatabase.LoadAssetAtPath<CombatJudgementConfig>(
                DATA + "Attacks/CombatJudgementConfig.asset"));
            Assign(_director, "player", _player.transform);
            _director.Initialize(_clock);

            var config = ScriptableObject.CreateInstance<PlayerHealthConfig>();
            _objects.Add(config);
            _health = _player.AddComponent<PlayerHealth>();
            Assign(_health, "config", config);
            Assign(_health, "combat", _director);
            Call(_health, "Awake");
            Call(_health, "OnEnable");

            _ash = Make("Ash", 0f).AddComponent<Shrine>();
            _ash.Configure("ash", "Ash Shrine", 0, ShrineKind.Ash);
            _courtyard = Make("Courtyard", 30f).AddComponent<Shrine>();
            _courtyard.Configure("courtyard", "Courtyard Shrine", 1, ShrineKind.Waypoint);
            _loop = Make("Loop", 0f).AddComponent<DreamLoop>();
            _loop.SetShrines(new[] { _ash, _courtyard });
            _loop.State.TouchShrine("courtyard");

            _teleporter = Make("Teleporter", 0f).AddComponent<ShrineTeleporter>();
            Assign(_teleporter, "health", _health);
            Assign(_teleporter, "combat", _director);
            _real = 50.0;
            _teleporter.SetClock(() => _real);
            Call(_teleporter, "Awake");
            Call(_teleporter, "OnEnable");

            _menu = Make("Menu", 0f).AddComponent<ShrineMenuView>();
            Assign(_menu, "loop", _loop);
            Assign(_menu, "teleporter", _teleporter);
            Assign(_menu, "health", _health);
            Call(_menu, "Awake");
            Call(_menu, "OnEnable");
        }

        [TearDown]
        public void TearDown()
        {
            Call(_menu, "OnDisable");
            foreach (Object o in _objects) if (o != null) Object.DestroyImmediate(o);
            _objects.Clear();
        }

        [Test]
        public void ChoosingAnotherShrine_MovesToItsStandPoint_OnTheBlackScreen()
        {
            _menu.Open(_ash);
            _menu.Move(1);
            _menu.Confirm();

            Assert.IsTrue(_teleporter.IsTeleporting);
            _real += 0.29;
            _teleporter.Step();
            Assert.AreEqual(0f, _player.transform.position.x, 1e-5f, "not moved before the black screen");
            _real += 0.01;
            _teleporter.Step();

            Assert.AreEqual(30f, _player.transform.position.x, 1e-5f);
            Assert.AreEqual(1f, _teleporter.Darkness, 1e-4f);
        }

        [Test]
        public void Teleporting_LocksControls_AndIsInvulnerable_UntilLightAgain()
        {
            _teleporter.Begin(new Vector2(30f, 0f));

            Assert.IsTrue(_health.ControlsLocked);
            Assert.IsTrue(_director.IsPlayerInvulnerable);
            _real += 0.3;
            _teleporter.Step();
            _real += 0.3;
            _teleporter.Step();

            Assert.IsFalse(_teleporter.IsTeleporting);
            Assert.IsFalse(_health.ControlsLocked);
            Assert.IsFalse(_director.IsPlayerInvulnerable);
        }

        [Test]
        public void Teleporting_DropsPendingAttacks_OnTheBlackScreen()
        {
            _director.Resolver.RegisterAttack(new AttackSpec("Saber", CombatResponse.Parry, 20), CombatSide.Left, 101.0);
            _teleporter.Begin(new Vector2(30f, 0f));

            _real += 0.3;
            _teleporter.Step();

            Assert.AreEqual(0, _director.Resolver.PendingAttacks.Count);
        }

        [Test]
        public void ConfirmingHere_ClosesWithoutMoving()
        {
            _menu.Open(_ash);

            _menu.Confirm();

            Assert.IsFalse(_menu.IsOpen);
            Assert.IsFalse(_teleporter.IsTeleporting);
        }

        [Test]
        public void MenuOpen_LocksControls_ButIsNotInvulnerable()
        {
            _menu.Open(_ash);

            Assert.IsTrue(_health.ControlsLocked);
            Assert.IsFalse(_director.IsPlayerInvulnerable);
        }

        [Test]
        public void Menu_ListsOnlyTouchedShrines_AfterWaking()
        {
            _loop.State.Wake();

            _menu.Open(_ash);

            Assert.AreEqual(1, _menu.Model.Entries.Count);
            Assert.AreEqual("ash", _menu.Model.Entries[0].Id);
        }

        [Test]
        public void PauseBlock_KeepsEscFromPausingWhileItHolds()
        {
            var cursor = Make("Cursor", 0f).AddComponent<GameplayCursorLock>();
            bool block = true;
            cursor.AddPauseBlock(() => block);

            cursor.PressPauseToggle();
            Assert.IsFalse(cursor.Paused);
            block = false;
            cursor.PressPauseToggle();
            Assert.IsTrue(cursor.Paused);
            cursor.SetPaused(false);
        }

        // ---------- harness ----------

        private GameObject Make(string name, float x)
        {
            var go = new GameObject(name);
            go.transform.position = new Vector3(x, 0f, 0f);
            _objects.Add(go);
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
            MethodInfo m = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            m?.Invoke(target, null);
        }
    }
}
