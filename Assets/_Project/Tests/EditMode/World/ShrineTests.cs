using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Sightless.Player;
using Sightless.World;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.World
{
    /// <summary>
    /// DEV-14 spec B (GDD 5.3): passing a Shrine touches it once per loop; only a rest Shrine refills; E is refused while a
    /// dialogue holds it, while dying or returning to SafeGround, and while the controls are locked.
    /// </summary>
    public class ShrineTests
    {
        private readonly List<Object> _objects = new List<Object>();
        private DreamLoop _loop;
        private ShrineInteractor _interactor;
        private PlayerHealth _health;
        private Shrine _ash, _courtyard, _gate;
        private readonly List<Shrine> _interacted = new List<Shrine>();
        private int _touched;

        [SetUp]
        public void SetUp()
        {
            _ash = MakeShrine("ash", "Ash Shrine", 0, ShrineKind.Ash, 0f);
            _courtyard = MakeShrine("courtyard", "Courtyard Shrine", 1, ShrineKind.Waypoint, 30f);
            _gate = MakeShrine("gate", "Gate Shrine", 2, ShrineKind.Rest, 60f);
            _loop = Make("Dream Loop", 0f).AddComponent<DreamLoop>();
            _loop.SetShrines(new[] { _gate, _ash, _courtyard });

            GameObject player = Make("Player", 0f);
            var config = ScriptableObject.CreateInstance<PlayerHealthConfig>();
            _objects.Add(config);
            _health = player.AddComponent<PlayerHealth>();
            Assign(_health, "config", config);
            Call(_health, "Awake");

            _interactor = Make("Interactor", 0f).AddComponent<ShrineInteractor>();
            Assign(_interactor, "loop", _loop);
            Assign(_interactor, "health", _health);
            _interactor.Interacted += s => _interacted.Add(s);
            _interactor.Touched += _ => _touched++;
            _interacted.Clear();
            _touched = 0;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _objects) if (o != null) Object.DestroyImmediate(o);
            _objects.Clear();
        }

        private static Rect BodyAt(float x) => new Rect(x - 0.3f, 0f, 0.6f, 1.6f);

        [Test]
        public void PassingAShrine_TouchesIt_OncePerLoop()
        {
            _interactor.Sense(BodyAt(30f));
            _interactor.Sense(BodyAt(30.5f));

            Assert.IsTrue(_loop.State.IsShrineTouched("courtyard"));
            Assert.IsTrue(_courtyard.IsLit);
            Assert.AreEqual(1, _touched);
        }

        [Test]
        public void AfterWaking_TheShrineIsTouchedAgain_OnTheNextPass()
        {
            _interactor.Sense(BodyAt(30f));
            _loop.State.Wake();
            _interactor.RefreshLit();
            Assert.IsFalse(_courtyard.IsLit);

            _interactor.Sense(BodyAt(30f));

            Assert.AreEqual(2, _touched);
            Assert.IsTrue(_courtyard.IsLit);
        }

        [Test]
        public void AshShrine_IsLitFromTheStart_AndPassingItTouchesNothingNew()
        {
            _interactor.RefreshLit();

            _interactor.Sense(BodyAt(0f));

            Assert.IsTrue(_ash.IsLit);
            Assert.AreEqual(0, _touched);
        }

        [Test]
        public void OutsideTheZone_NothingIsTouched()
        {
            _interactor.Sense(BodyAt(31.5f));

            Assert.IsNull(_interactor.Current);
            Assert.IsFalse(_loop.State.IsShrineTouched("courtyard"));
        }

        [Test]
        public void WhileDying_PassingDoesNotTouch()
        {
            _health.TakeDamage(100, 0.0);

            _interactor.Sense(BodyAt(30f));

            Assert.IsFalse(_loop.State.IsShrineTouched("courtyard"));
        }

        [Test]
        public void E_AtARestShrine_RefillsHealthAndTea_ThenOpensTheMenu()
        {
            _health.TakeDamage(50, 0.0);
            _health.SetTeaCharges(0);
            _interactor.Sense(BodyAt(60f));

            Assert.IsTrue(_interactor.PressInteract());

            Assert.AreEqual(100, _health.Model.Current);
            Assert.AreEqual(2, _health.Model.TeaCharges);
            CollectionAssert.AreEqual(new[] { _gate }, _interacted);
        }

        [Test]
        public void E_AtAWaypointOrTheAshShrine_DoesNotRefill()
        {
            _health.TakeDamage(50, 0.0);
            _health.SetTeaCharges(0);

            _interactor.Sense(BodyAt(30f));
            _interactor.PressInteract();
            _interactor.Sense(BodyAt(0f));
            _interactor.PressInteract();

            Assert.AreEqual(50, _health.Model.Current);
            Assert.AreEqual(0, _health.Model.TeaCharges);
            Assert.AreEqual(2, _interacted.Count, "the menu still opens");
        }

        [Test]
        public void E_IsRefused_WhileDying()
        {
            _interactor.Sense(BodyAt(60f));
            _health.TakeDamage(100, 0.0);

            Assert.IsFalse(_interactor.PressInteract());
            Assert.AreEqual(0, _interacted.Count);
        }

        [Test]
        public void E_IsRefused_WhileAControlLockHolds()
        {
            _interactor.Sense(BodyAt(60f));
            _health.AddControlLock(() => true);

            Assert.IsFalse(_interactor.PressInteract());
        }

        [Test]
        public void E_IsRefused_OutsideAShrine()
        {
            _interactor.Sense(BodyAt(45f));

            Assert.IsFalse(_interactor.PressInteract());
        }

        [Test]
        public void Rules_DialogueHoldingE_Dying_OrLocked_RefuseE()
        {
            Assert.IsTrue(ShrineRules.MayInteract(true, false, true, false));
            Assert.IsFalse(ShrineRules.MayInteract(true, true, true, false), "dialogue");
            Assert.IsFalse(ShrineRules.MayInteract(true, false, false, false), "dying / SafeGround");
            Assert.IsFalse(ShrineRules.MayInteract(true, false, true, true), "locked");
            Assert.IsFalse(ShrineRules.MayInteract(false, false, true, false), "not in a zone");
        }

        [Test]
        public void Rules_OnlyTheRestShrineRefills_OnlyTheAshShrineIsAlwaysTouched()
        {
            Assert.IsTrue(ShrineRules.Refills(ShrineKind.Rest));
            Assert.IsFalse(ShrineRules.Refills(ShrineKind.Waypoint));
            Assert.IsFalse(ShrineRules.Refills(ShrineKind.Ash));
            Assert.IsTrue(ShrineRules.AlwaysTouched(ShrineKind.Ash));
            Assert.IsFalse(ShrineRules.AlwaysTouched(ShrineKind.Rest));
        }

        [Test]
        public void Zone_IsTwoWideThreeTall_StandingOnTheShrine()
        {
            Rect z = _courtyard.Zone;

            Assert.AreEqual(29f, z.xMin, 1e-5f);
            Assert.AreEqual(31f, z.xMax, 1e-5f);
            Assert.AreEqual(0f, z.yMin, 1e-5f);
            Assert.AreEqual(3f, z.yMax, 1e-5f);
        }

        [Test]
        public void DreamLoop_WakesAtTheAshShrine_WhicheverOrderTheShrinesAreListed()
        {
            Assert.AreSame(_ash, _loop.AshShrine);
            Assert.IsTrue(_loop.TryGetWakePoint(out Vector2 feet));
            Assert.AreEqual(Vector2.zero, feet);
        }

        // ---------- harness ----------

        private Shrine MakeShrine(string id, string name, int order, ShrineKind kind, float x)
        {
            Shrine s = Make(name, x).AddComponent<Shrine>();
            s.Configure(id, name, order, kind);
            return s;
        }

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
            m.Invoke(target, null);
        }
    }
}
