using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Sightless.Combat;
using Sightless.Enemies;
using Sightless.Player;
using Sightless.Tests.Combat;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.Enemies
{
    /// <summary>
    /// LD-01 hooks on the real enemies: the Tell 1 preview (no attack, no Tell1Started, cancelled when disabled), the
    /// held state (out of the targets and the turns, nothing planned; back in when released), the per-enemy lead time,
    /// and the Spearman's PulledThrough event.
    /// </summary>
    public class PrologueEnemyHooksTests
    {
        private const double FRAME = 1.0 / 60.0;
        private const double T0 = 100.0;
        private const string DATA = "Assets/_Project/Data/";

        private readonly List<Object> _objects = new List<Object>();
        private FakeClock _clock;
        private CombatDirector _director;
        private GameObject _player;
        private readonly List<Tell1Info> _tell1s = new List<Tell1Info>();

        [SetUp]
        public void SetUp()
        {
            _clock = new FakeClock(T0);
            _player = Make("Player", 0f);
            _director = Make("Combat", 0f).AddComponent<CombatDirector>();
            Assign(_director, "judgementConfig", Load<CombatJudgementConfig>("Attacks/CombatJudgementConfig.asset"));
            Assign(_director, "player", _player.transform);
            _director.Initialize(_clock);
            _tell1s.Clear();
            _director.Tell1Started += _tell1s.Add;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _objects) Object.DestroyImmediate(o);
            _objects.Clear();
        }

        // ---------- Tell 1 preview ----------

        [Test]
        public void Preview_RegistersNoAttack_RaisesNoTell1Started()
        {
            SaberBandit saber = MakeSaber(held: false);
            bool held = true;
            _director.AddComboHold(() => held); // as before the TEACH lines

            double start = saber.PlayTell1Preview(T0 + 0.3);
            for (int i = 0; i < 60 * 3; i++) Frame(saber);

            Assert.AreEqual(T0 + 0.3, start, 1e-9);
            Assert.AreEqual(0, saber.LiveAttackCount, "nothing to answer");
            CollectionAssert.IsEmpty(_tell1s, "no CALL for the preview");
        }

        [Test]
        public void Preview_CancelledWhenDisabledOrHeld()
        {
            SaberBandit saber = MakeSaber(held: false);

            saber.PlayTell1Preview(T0 + 0.3);
            Assert.AreEqual(T0 + 0.3, saber.Tell1PreviewStart, 1e-9);
            Call(saber, "OnDisable");
            Assert.IsNaN(saber.Tell1PreviewStart);

            Call(saber, "OnEnable");
            saber.PlayTell1Preview(T0 + 0.3);
            saber.SetHeld(true);
            Assert.IsNaN(saber.Tell1PreviewStart);
        }

        // ---------- held ----------

        [Test]
        public void Held_NotATarget_PlansNothing_NotInTheTurns()
        {
            SaberBandit saber = MakeSaber(held: true);

            for (int i = 0; i < 60 * 20; i++) Frame(saber);

            Assert.IsTrue(saber.IsHeld);
            CollectionAssert.DoesNotContain(_director.Targets, saber, "a Strike passes through");
            Assert.AreEqual(0, saber.LiveAttackCount);
            CollectionAssert.IsEmpty(_tell1s);
            Assert.IsFalse(_director.AttackTurns.IsEngaged(saber));
        }

        [Test]
        public void Released_BackInTheFight_AttacksAfterItsFirstDelay()
        {
            SaberBandit saber = MakeSaber(held: true);
            for (int i = 0; i < 60 * 5; i++) Frame(saber);

            saber.SetHeld(false);
            double released = _clock.Now;
            CollectionAssert.Contains(_director.Targets, saber);
            RunUntilPlanned(saber);

            IncomingAttack a = LiveAttack(saber, 0);
            Assert.Greater(a.ActiveTime - a.LeadTime, released + 1.0, "the rhythm restarts from the release (first delay)");
        }

        [Test]
        public void HeldAgain_LeavesTheFight_CancelsWhatIsComing()
        {
            SaberBandit saber = MakeSaber(held: false);
            RunUntilPlanned(saber);

            saber.SetHeld(true);

            Assert.AreEqual(0, saber.LiveAttackCount);
            CollectionAssert.DoesNotContain(_director.Targets, saber);
        }

        [Test]
        public void ResetToStart_WhileHeld_StaysOutOfTheFight()
        {
            SaberBandit saber = MakeSaber(held: true);
            saber.Health.TakeDamage(10);

            saber.ResetToStart(new Vector3(-3f, 0f, 0f));

            Assert.IsTrue(saber.IsHeld);
            CollectionAssert.DoesNotContain(_director.Targets, saber);
            Assert.AreEqual(saber.Health.Max, saber.Health.Current);
        }

        [Test]
        public void DeadEnemy_ResetWhileHeld_ComesBackHeld()
        {
            SaberBandit saber = MakeSaber(held: false);
            saber.gameObject.SetActive(false); // as after a death (edit mode: callbacks by hand)
            Call(saber, "OnDisable");
            saber.SetHeld(true);

            saber.ResetToStart(new Vector3(-3f, 0f, 0f));
            Call(saber, "OnEnable");

            Assert.IsTrue(saber.gameObject.activeSelf);
            CollectionAssert.DoesNotContain(_director.Targets, saber);
        }

        // ---------- lead time ----------

        [Test]
        public void LeadOverride_MovesTell1_ToOneAndAHalfSecondsBeforeT()
        {
            SaberBandit saber = MakeSaber(held: false, leadOverride: 1.5f);

            RunUntilPlanned(saber);

            Assert.AreEqual(1.5f, saber.LeadTimeSeconds, 1e-6f);
            Assert.AreEqual(1.5, LiveAttack(saber, 0).LeadTime, 1e-6);
        }

        [Test]
        public void NoOverride_UsesTheAssetsLeadTime()
        {
            SaberBandit saber = MakeSaber(held: false);

            Assert.AreEqual(saber.Attack.LeadTimeSeconds, saber.LeadTimeSeconds, 1e-6f);
        }

        // ---------- Spearman ----------

        [Test]
        public void Spearman_PerfectDodgePulledThrough_RaisesPulledThrough()
        {
            var box = _player.AddComponent<BoxCollider2D>();
            box.size = new Vector2(0.6f, 1.8f);
            box.offset = new Vector2(0f, 0.9f);
            _player.AddComponent<Rigidbody2D>();
            var motor = _player.AddComponent<PlayerMotor>();
            Assign(motor, "config", Load<PlayerMovementConfig>("Config/PlayerMovementConfig.asset"));
            Call(motor, "Awake");
            object model = typeof(PlayerMotor).GetField("_model", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(motor);
            model.GetType().GetMethod("ResetState").Invoke(model, new object[] { true });

            Spearman spear = MakeEnemy<Spearman>("Spearman", 2f, "Attacks/Attack_Spear.asset", "Attacks/Rhythm_Spearman.asset",
                "Enemies/Enemy_Spearman.asset", held: false, leadOverride: 0f);
            int pulled = 0;
            spear.PulledThrough += s => pulled++;

            _director.Resolver.RegisterAttack(spear.Attack.ToSpec(), CombatSide.Right, T0 + 0.5, 1.0, spear);
            _clock.Now = T0 + 0.5;
            _director.Resolver.Submit(CombatResponse.Dodge, CombatSide.Right, T0 + 0.5);

            Assert.AreEqual(1, pulled);
        }

        // ---------- harness ----------

        private SaberBandit MakeSaber(bool held, float leadOverride = 0f) =>
            MakeEnemy<SaberBandit>("Saber Bandit", -1.8f, "Attacks/Attack_Saber.asset", "Attacks/Rhythm_SaberBandit.asset",
                "Enemies/Enemy_SaberBandit.asset", held, leadOverride);

        private TEnemy MakeEnemy<TEnemy>(string name, float x, string attack, string rhythm, string profile, bool held,
            float leadOverride) where TEnemy : RhythmEnemy
        {
            TEnemy e = Make(name, x).AddComponent<TEnemy>();
            Assign(e, "attack", Load<AttackDefinition>(attack));
            Assign(e, "rhythm", Load<EnemyRhythm>(rhythm));
            Assign(e, "profile", Load<EnemyCombatProfile>(profile));
            Assign(e, "combat", _director);
            var so = new SerializedObject(e);
            so.FindProperty("held").boolValue = held;
            so.FindProperty("leadTimeOverrideSeconds").floatValue = leadOverride;
            so.ApplyModifiedPropertiesWithoutUndo();
            Call(e, "Awake");
            Call(e, "OnEnable");
            Call(e, "Start");
            return e;
        }

        private void RunUntilPlanned(RhythmEnemy e)
        {
            for (int i = 0; i < 60 * 20 && e.LiveAttackCount == 0; i++) Frame(e);
            Assert.Greater(e.LiveAttackCount, 0, "never planned");
        }

        private void Frame(RhythmEnemy e)
        {
            _clock.Now += FRAME;
            Call(e, "Update");
            Call(_director, "Update");
        }

        private static IncomingAttack LiveAttack(RhythmEnemy e, int index)
        {
            object live = typeof(RhythmEnemy).GetField("_live", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(e);
            return (IncomingAttack)live.GetType().GetMethod("AttackAt").Invoke(live, new object[] { index });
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
