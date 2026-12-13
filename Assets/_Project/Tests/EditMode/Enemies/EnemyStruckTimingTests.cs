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
    /// DEV-26 spec A (GDD v2.2 2.5): a Strike on an ordinary enemy deals damage but never interrupts, slows or reschedules
    /// anything. A real Saber Bandit on a fake game clock is run twice, once left alone and once struck every half second
    /// (while it waits, during its Tell 1 → Tell 2 → T, during its recovery): every Tell 1, every T and every judgement
    /// must come at the same times.
    /// </summary>
    public class EnemyStruckTimingTests
    {
        private const double FRAME = 1.0 / 60.0;
        private const double START = 100.0;
        private const double RUN_SECONDS = 14.0;
        private const double STRIKE_EVERY = 0.5;
        private const int STRIKE_DAMAGE = 1;
        private const string DATA = "Assets/_Project/Data/";

        private readonly List<GameObject> _objects = new List<GameObject>();

        private sealed class World
        {
            public FakeClock Clock;
            public CombatDirector Director;
            public SaberBandit Saber;
            public readonly List<double> Tell1s = new List<double>();
            public readonly List<(CombatResult result, double activeTime, double at)> Judged =
                new List<(CombatResult, double, double)>();
            public readonly List<StrikeOutcome> Struck = new List<StrikeOutcome>();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _objects) Object.DestroyImmediate(go);
            _objects.Clear();
        }

        [Test]
        public void StrikesAtEveryPhase_ChangeNoTell1_NoT_NoJudgement()
        {
            World alone = Build();
            Run(alone, RUN_SECONDS, strike: false);
            World struck = Build();
            Run(struck, RUN_SECONDS, strike: true);

            Assert.GreaterOrEqual(alone.Tell1s.Count, 3, "at least three combos in the run");
            Assert.Greater(struck.Struck.Count, 20);
            Assert.IsTrue(struck.Struck.TrueForAll(o => o.Damage == STRIKE_DAMAGE && !o.Guarded),
                "every Strike hurt, none guarded");
            CollectionAssert.AreEqual(alone.Tell1s, struck.Tell1s, "every Tell 1 at the same time");
            Assert.AreEqual(alone.Judged.Count, struck.Judged.Count, "same number of judgements");
            for (int i = 0; i < alone.Judged.Count; i++)
            {
                Assert.AreEqual(alone.Judged[i].result, struck.Judged[i].result, $"judgement {i}");
                Assert.AreEqual(alone.Judged[i].activeTime, struck.Judged[i].activeTime, 1e-9, $"T of attack {i}");
                Assert.AreEqual(alone.Judged[i].at, struck.Judged[i].at, 1e-9, $"judged at the same frame ({i})");
            }
            Assert.IsTrue(struck.Judged.TrueForAll(j => j.result == CombatResult.Hit),
                "every attack reached T and hit the player (unanswered): none cancelled");
        }

        [Test]
        public void StrikeDuringTheWindUp_KeepsTheAttackLive_AtItsOwnT()
        {
            World w = Build();
            RunUntilPlanned(w);
            IncomingAttack attack = LiveAttack(w.Saber, 0);
            double t = attack.ActiveTime;
            double tell1 = t - attack.LeadTime;
            while (w.Clock.Now < tell1 + 0.2) Frame(w);

            Assert.IsTrue(w.Saber.TryReceiveStrike(StrikeKind.Combo, STRIKE_DAMAGE, STRIKE_DAMAGE, w.Clock.Now,
                out StrikeOutcome o));
            Frame(w);

            Assert.AreEqual(STRIKE_DAMAGE, o.Damage);
            Assert.IsFalse(attack.IsCancelled);
            Assert.AreSame(attack, LiveAttack(w.Saber, 0));
            Assert.AreEqual(t, attack.ActiveTime, 1e-12);
            Assert.AreEqual(w.Saber.Health.Max - STRIKE_DAMAGE, w.Saber.Health.Current);
        }

        // ---------- red flush instead of Hurt (spec E) ----------

        [TestCase(false)]
        [TestCase(true)]
        public void Strike_FlushesTheBodyRedForPointOneSecond(bool placeholder)
        {
            World w = Build();
            SpriteRenderer body = Make("Body", -1.8f).AddComponent<SpriteRenderer>();
            body.color = Color.white;
            AssignBody(w.Saber, body, placeholder);
            RunUntilPlanned(w);

            Assert.IsTrue(w.Saber.TryReceiveStrike(StrikeKind.Combo, STRIKE_DAMAGE, STRIKE_DAMAGE, w.Clock.Now, out _));
            Call(w.Saber, "LateUpdate");
            Color red = EnemyFeedbackConfig.DefaultHurtFlashTint;
            Assert.IsTrue(w.Saber.IsFlushingRed);
            Assert.AreEqual(red.r, body.color.r, 1e-4f);
            Assert.AreEqual(red.g, body.color.g, 1e-4f);
            Assert.AreEqual(red.b, body.color.b, 1e-4f);

            w.Clock.Now += 0.1 + 1e-6;
            Call(w.Saber, "LateUpdate");
            Assert.IsFalse(w.Saber.IsFlushingRed);
            Assert.AreNotEqual(red, body.color, "back to its own colour");
            if (!placeholder) Assert.AreEqual(Color.white, body.color);
        }

        private static void AssignBody(RhythmEnemy e, SpriteRenderer body, bool tint)
        {
            var so = new SerializedObject(e);
            so.FindProperty("body").objectReferenceValue = body;
            so.FindProperty("tintBody").boolValue = tint;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------- no new combo during an Opening or a Stagger (spec B) ----------

        [TestCase(VulnerabilityState.Opening)]
        [TestCase(VulnerabilityState.Staggered)]
        public void WindowOverTheNextTell1_PushesItJustPastTheWindow_WithoutSkippingTheCombo(VulnerabilityState window)
        {
            World w = Build();
            RunUntilPlanned(w);
            IncomingAttack first = LiveAttack(w.Saber, 0);
            while (w.Saber.LiveAttackCount > 0) Frame(w); // the first combo plays out (unanswered)
            double desiredTell1 = Planner(w.Saber).DesiredTell1;
            Assert.Greater(desiredTell1, first.ActiveTime);
            int tell1sBefore = w.Tell1s.Count;

            // A window that opens before the next combo is planned and still runs at its Tell 1.
            double open = desiredTell1 - 0.3;
            while (w.Clock.Now < open) Frame(w);
            double windowEnd = window == VulnerabilityState.Opening
                ? Open(w.Saber, w.Clock.Now)
                : Stagger(w.Saber, w.Clock.Now);
            Assert.Greater(windowEnd, desiredTell1, "the window covers the Tell 1 the rhythm wanted");

            while (w.Clock.Now < windowEnd + 2.0) Frame(w);

            Assert.Greater(w.Tell1s.Count, tell1sBefore, "the combo still comes");
            double next = w.Tell1s[tell1sBefore];
            Assert.GreaterOrEqual(next, windowEnd - 1e-9, "no Tell 1 inside the window");
            Assert.Less(next, windowEnd + 0.5, "right after the window, not a whole combo later");
        }

        private static double Open(RhythmEnemy e, double t)
        {
            Assert.IsTrue(e.Vulnerability.OnPartialOrDodge(t, isLastHit: true));
            return e.Vulnerability.OpeningEnd;
        }

        private static double Stagger(RhythmEnemy e, double t)
        {
            e.Vulnerability.OnPerfect(t, isLastHit: true);
            return e.Vulnerability.StaggerEnd;
        }

        private static ComboPlanner Planner(RhythmEnemy e) =>
            (ComboPlanner)typeof(RhythmEnemy).GetField("_planner", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(e);

        // ---------- harness ----------

        private World Build()
        {
            var w = new World { Clock = new FakeClock(START) };
            GameObject player = Make("Player", 0f);
            w.Director = Make("Combat", 0f).AddComponent<CombatDirector>();
            Assign(w.Director, "judgementConfig", Load<CombatJudgementConfig>("Attacks/CombatJudgementConfig.asset"));
            Assign(w.Director, "player", player.transform);
            w.Director.Initialize(w.Clock);
            w.Director.Tell1Started += i => w.Tell1s.Add(i.DspTime);
            w.Director.Judged += r =>
            {
                if (r.Attack != null) w.Judged.Add((r.Result, r.Attack.ActiveTime, w.Clock.Now));
            };
            w.Saber = Make("Saber Bandit", -1.8f).AddComponent<SaberBandit>();
            Assign(w.Saber, "attack", Load<AttackDefinition>("Attacks/Attack_Saber.asset"));
            Assign(w.Saber, "rhythm", Load<EnemyRhythm>("Attacks/Rhythm_SaberBandit.asset"));
            Assign(w.Saber, "profile", Load<EnemyCombatProfile>("Enemies/Enemy_SaberBandit.asset"));
            Assign(w.Saber, "combat", w.Director);
            Call(w.Saber, "Awake");
            Call(w.Saber, "OnEnable");
            Call(w.Saber, "Start");
            w.Saber.Struck += o => w.Struck.Add(o);
            return w;
        }

        private static void Run(World w, double seconds, bool strike)
        {
            double end = START + seconds;
            double nextStrike = START + STRIKE_EVERY;
            while (w.Clock.Now < end)
            {
                Frame(w);
                if (!strike || w.Clock.Now < nextStrike) continue;
                nextStrike += STRIKE_EVERY;
                Assert.IsTrue(w.Saber.TryReceiveStrike(StrikeKind.Combo, STRIKE_DAMAGE, STRIKE_DAMAGE, w.Clock.Now, out _));
            }
        }

        private static void RunUntilPlanned(World w)
        {
            for (int i = 0; i < 60 * 20 && w.Saber.LiveAttackCount == 0; i++) Frame(w);
            Assert.Greater(w.Saber.LiveAttackCount, 0, "never planned");
        }

        private static void Frame(World w)
        {
            w.Clock.Now += FRAME;
            Call(w.Saber, "Update");
            Call(w.Director, "Update");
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

        private static IncomingAttack LiveAttack(RhythmEnemy enemy, int index)
        {
            object live = typeof(RhythmEnemy).GetField("_live", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(enemy);
            return (IncomingAttack)live.GetType().GetMethod("AttackAt").Invoke(live, new object[] { index });
        }
    }
}
