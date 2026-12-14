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
    /// DEV-27 (user decision Q2): <see cref="CombatDirector.AttackGlintDue"/> is raised at T − 0.25 s for every attack of
    /// every enemy, in the first frame at or after it (at most one frame late), whatever the attack's Tell 2 sound offset;
    /// DEV-28: only on the first hit of a combo; never for an attack cancelled before it; still for one cancelled in the very frame its glint
    /// came, before the enemy's Update announced it (Q9).
    /// </summary>
    public class AttackGlintDueTests
    {
        private const double FRAME = 1.0 / 60.0;
        private const double LEAD = EnemyFeedbackConfig.DEFAULT_GLINT_LEAD_SECONDS;
        private const string DATA = "Assets/_Project/Data/";

        private readonly List<GameObject> _objects = new List<GameObject>();
        private FakeClock _clock;
        private CombatDirector _director;
        private RhythmEnemy _enemy;
        private EnemyRhythm _rhythm; // a known number of hits (DEV-28), or null for the real asset
        private readonly List<(AttackGlintInfo info, double raisedAt)> _glints = new List<(AttackGlintInfo, double)>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _objects) Object.DestroyImmediate(go);
            _objects.Clear();
            _glints.Clear();
            if (_rhythm != null) Object.DestroyImmediate(_rhythm);
            _rhythm = null;
        }

        [TestCase(typeof(SaberBandit), "Saber", "SaberBandit", "SaberBandit", -1.8f)]
        [TestCase(typeof(Spearman), "Spear", "Spearman", "Spearman", -2.5f)]
        [TestCase(typeof(DartThrower), "Darts", "DartThrower", "DartThrower", -7f)]
        public void EveryEnemy_GlintsAQuarterSecondBeforeT_NotAtItsTell2(System.Type type, string attack, string rhythm,
            string profile, float x)
        {
            Build(type, attack, rhythm, profile, x);
            RunUntilPlanned();
            IncomingAttack a = LiveAttack(0);
            double glint = a.ActiveTime - LEAD;
            Assert.AreEqual(LEAD, _enemy.GlintLeadSeconds, 1e-6);

            while (_clock.Now + FRAME < glint - 1e-9) Frame();
            CollectionAssert.IsEmpty(_glints, "nothing before the glint moment");
            Frame();
            Frame();

            Assert.AreEqual(1, _glints.Count);
            (AttackGlintInfo info, double raisedAt) = _glints[0];
            Assert.GreaterOrEqual(raisedAt, glint - 1e-9);
            Assert.Less(raisedAt - glint, FRAME + 1e-9, "at most one frame late");
            Assert.AreEqual(glint, info.GlintTime, 1e-9);
            Assert.AreEqual(a.ActiveTime, info.ActiveTime, 1e-9);
            Assert.AreSame(_enemy, info.Source);
            if (System.Math.Abs(_enemy.Attack.Tell2OffsetSeconds - LEAD) > 1e-3)
                Assert.AreNotEqual(a.ActiveTime - _enemy.Attack.Tell2OffsetSeconds, info.GlintTime, "not tied to Tell 2");
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void SaberCombo_GlintsOnlyOnItsFirstHit(int hits)
        {
            // Arrange
            _rhythm = TestRhythms.Pattern(null, 0.5f, hits);
            BuildSaber();
            RunUntilPlanned();
            Assert.AreEqual(hits, _enemy.LiveAttackCount);
            double t1 = LiveAttack(0).ActiveTime, tLast = LiveAttack(hits - 1).ActiveTime;

            // Act
            while (_clock.Now < tLast + 0.1) Frame();

            // Assert
            Assert.AreEqual(1, _glints.Count, "the eye says when the combo starts");
            Assert.AreEqual(t1 - LEAD, _glints[0].info.GlintTime, 1e-9);
            Assert.AreEqual(hits == 1, _glints[0].info.IsLastHit);
        }

        [TestCase(1)]
        [TestCase(3)]
        public void LastPlannedActiveTime_IsTheTOfTheLastHitActuallyPlanned(int hits)
        {
            _rhythm = TestRhythms.Pattern(null, 0.5f, hits);
            BuildSaber();

            RunUntilPlanned();

            Assert.AreEqual(LiveAttack(hits - 1).ActiveTime, _enemy.LastPlannedActiveTime, 1e-9);
            Assert.AreEqual(hits, LiveAttack(0).ComboHits);
            Assert.AreEqual(hits - 1, LiveAttack(hits - 1).HitIndex);
        }

        [Test]
        public void PlayerDiesBeforeTheGlint_NoGlint()
        {
            BuildSaber();
            RunUntilPlanned();
            _director.HoldNewCombosUntil(_clock.Now + 30.0);
            _director.CancelEnemyAttacks();
            for (int i = 0; i < 60 * 5; i++) Frame();
            CollectionAssert.IsEmpty(_glints);
        }

        [Test]
        public void CancelledInTheFrameItsGlintCame_StillGlints()
        {
            BuildSaber();
            RunUntilPlanned();
            double glint = LiveAttack(0).ActiveTime - LEAD;
            while (_clock.Now + FRAME < glint - 1e-9) Frame();
            CollectionAssert.IsEmpty(_glints);

            _clock.Now = glint + 0.001; // the glint moment has come; the enemy's Update has not run yet this frame
            _director.HoldNewCombosUntil(_clock.Now + 30.0);
            _director.CancelEnemyAttacks();

            Assert.AreEqual(1, _glints.Count, "the attack was live at its glint moment");
            Frame();
            Assert.AreEqual(1, _glints.Count, "the second hit, cancelled before its glint, never glints");
        }

        // ---------- the drawn glint (EnemyTellGlint) ----------

        // headHeight 0: the placeholder block, glint over the body height; otherwise over the stored head top (a sprite).
        [TestCase(0f)]
        [TestCase(1.25f)]
        public void Glint_ShowsAboveTheHead_WhiteUnflipped_ThenHides_AndIgnoresTheRedFlush(float headHeight)
        {
            BuildSaber();
            SpriteRenderer body = Make("Body", -1.8f).AddComponent<SpriteRenderer>();
            var so = new SerializedObject(_enemy);
            so.FindProperty("body").objectReferenceValue = body;
            so.ApplyModifiedPropertiesWithoutUndo();
            SpriteRenderer glint = Make("Tell glint", -1.8f).AddComponent<SpriteRenderer>();
            glint.enabled = false;
            var view = _enemy.gameObject.AddComponent<EnemyTellGlint>();
            Assign(view, "enemy", _enemy);
            Assign(view, "glint", glint);
            var vso = new SerializedObject(view);
            vso.FindProperty("headHeight").floatValue = headHeight;
            vso.ApplyModifiedPropertiesWithoutUndo();
            Call(view, "Awake");
            Call(view, "OnEnable");

            RunUntilPlanned();
            double glintTime = LiveAttack(0).ActiveTime - LEAD;
            while (_clock.Now + FRAME < glintTime - 1e-9) { Frame(); Call(view, "LateUpdate"); }
            Assert.IsFalse(glint.enabled, "hidden before its moment");

            Frame();
            _enemy.TryReceiveStrike(StrikeKind.Combo, 1, 1, _clock.Now, out _); // red flush on the body at the same time
            Call(_enemy, "LateUpdate");
            Call(view, "LateUpdate");

            Assert.IsTrue(glint.enabled);
            float head = headHeight > 0f ? headHeight : _enemy.BodyHeight;
            Assert.AreEqual(head, view.HeadHeight, 1e-6f);
            Assert.AreEqual(_enemy.Position.y + head + EnemyFeedbackConfig.DEFAULT_GLINT_HEIGHT, glint.transform.position.y,
                1e-4f);
            Assert.AreEqual(_enemy.Position.x, glint.transform.position.x, 1e-4f);
            Assert.AreEqual(1f, glint.transform.localScale.x, 1e-4f);
            Assert.AreEqual((Color)EnemyFeedbackConfig.DefaultGlintColor, glint.color, "white, not red");
            Assert.IsFalse(glint.flipX);
            Assert.IsTrue(_enemy.IsFlushingRed);

            while (_clock.Now < glintTime + 0.2) { Frame(); Call(view, "LateUpdate"); }
            Assert.IsFalse(glint.enabled, "gone 0.2 s after its moment");
        }

        // ---------- harness ----------

        private void BuildSaber() => Build(typeof(SaberBandit), "Saber", "SaberBandit", "SaberBandit", -1.8f);

        private void Build(System.Type type, string attack, string rhythm, string profile, float x)
        {
            _clock = new FakeClock(100.0);
            GameObject player = Make("Player", 0f);
            _director = Make("Combat", 0f).AddComponent<CombatDirector>();
            Assign(_director, "judgementConfig", Load<CombatJudgementConfig>("Attacks/CombatJudgementConfig.asset"));
            Assign(_director, "player", player.transform);
            _director.Initialize(_clock);
            _director.AttackGlintDue += i => _glints.Add((i, _clock.Now));
            _enemy = (RhythmEnemy)Make(type.Name, x).AddComponent(type);
            Assign(_enemy, "attack", Load<AttackDefinition>($"Attacks/Attack_{attack}.asset"));
            Assign(_enemy, "rhythm", _rhythm != null ? _rhythm : Load<EnemyRhythm>($"Attacks/Rhythm_{rhythm}.asset"));
            Assign(_enemy, "profile", Load<EnemyCombatProfile>($"Enemies/Enemy_{profile}.asset"));
            Assign(_enemy, "combat", _director);
            Call(_enemy, "Awake");
            Call(_enemy, "OnEnable");
            Call(_enemy, "Start");
        }

        private void RunUntilPlanned()
        {
            for (int i = 0; i < 60 * 20 && _enemy.LiveAttackCount == 0; i++) Frame();
            Assert.Greater(_enemy.LiveAttackCount, 0, "never planned");
        }

        private void Frame()
        {
            _clock.Now += FRAME;
            Call(_enemy, "Update");
            Call(_director, "Update");
        }

        private void BeginStagger(double t, bool isLastHit) =>
            typeof(RhythmEnemy).GetMethod("BeginStagger", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(_enemy, new object[] { t, isLastHit });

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
            object live = typeof(RhythmEnemy).GetField("_live", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_enemy);
            return (IncomingAttack)live.GetType().GetMethod("AttackAt").Invoke(live, new object[] { index });
        }
    }
}
