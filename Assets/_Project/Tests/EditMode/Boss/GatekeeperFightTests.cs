using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Sightless.Combat;
using Sightless.Enemies;
using Sightless.Tests.Combat;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.Boss
{
    /// <summary>
    /// DEV-15: the real Gatekeeper (its assets, the resolver, the director) on a fake clock: the Heavy needs a Dodge, a
    /// Perfect Dodge staggers it for 1.0 s, a Parry on it is a Hit for 40; three guarded Strikes between combos make it
    /// backstep, none while a combo plays; a dream reset gives the fight back at full health.
    /// </summary>
    public class GatekeeperFightTests
    {
        private const double FRAME = 1.0 / 60.0;
        private const string BOSS = "Assets/_Project/Data/Boss/";

        private readonly List<GameObject> _objects = new List<GameObject>();
        private FakeClock _clock;
        private CombatDirector _director;
        private Gatekeeper _boss;

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _objects) Object.DestroyImmediate(go);
            _objects.Clear();
        }

        [Test]
        public void Heavy_IsADodgeAttack_Of40()
        {
            Build(0f, -1.5f);

            AttackDefinition heavy = _boss.AttackOf(HeavyOf());

            Assert.AreEqual(CombatResponse.Dodge, heavy.CorrectResponse);
            Assert.AreEqual(40, heavy.Damage);
            Assert.AreEqual(GatekeeperHit.Heavy, _boss.KindOf(HeavyOf()));
        }

        [Test]
        public void Heavy_PerfectDodge_Staggers1Second()
        {
            Build(0f, -1.5f);
            IncomingAttack heavy = HeavyOf();

            RunUntil(heavy.ActiveTime - FRAME);
            _clock.Now = heavy.ActiveTime;
            JudgementRecord r = _director.Resolver.Submit(CombatResponse.Dodge, CombatSide.Left, heavy.ActiveTime);
            RunUntil(heavy.ActiveTime + 0.3);

            Assert.AreEqual(CombatResult.Perfect, r.Result);
            Assert.IsTrue(_boss.IsStaggered);
            Assert.AreEqual(1.0, _boss.Vulnerability.StaggerEnd - _boss.Vulnerability.StaggerStart, 1e-6);
        }

        [Test]
        public void Heavy_ParryIsAHit()
        {
            Build(0f, -1.5f);
            IncomingAttack heavy = HeavyOf();

            RunUntil(heavy.ActiveTime - FRAME);
            _clock.Now = heavy.ActiveTime;
            JudgementRecord r = _director.Resolver.Submit(CombatResponse.Parry, CombatSide.Left, heavy.ActiveTime);

            Assert.AreEqual(CombatResult.Hit, r.Result);
            Assert.AreEqual(40, _boss.AttackOf(heavy).Damage);
        }

        [Test]
        public void ThreeGuardedStrikes_WithinASecond_BetweenCombos_MakeItBackstep3Units()
        {
            Build(0f, -8f, startFight: false);
            _boss.BeginFight(); // far from the player: it is walking to its opener, between combos
            RunUntil(_clock.Now + 0.1);
            float x0 = _boss.transform.position.x;

            for (int i = 0; i < 3; i++)
            {
                Assert.IsTrue(_boss.TryReceiveStrike(StrikeKind.Combo, 10, 10, _clock.Now, out StrikeOutcome o));
                Assert.IsTrue(o.Guarded, "a Strike outside Stagger and Opening is guarded");
                Assert.AreEqual(0, o.Damage);
                RunUntil(_clock.Now + 0.2);
            }
            RunUntil(_clock.Now + 0.4);

            Assert.AreEqual(300, _boss.Health.Current, "no damage");
            Assert.AreEqual(x0 + 3f, _boss.transform.position.x, 0.5f, "3 units away from the player");
            Assert.AreEqual(Gatekeeper.FightPhase.Combo, _boss.Phase, "Tell 1 of the next combo at once");
        }

        [Test]
        public void GuardedStrikes_WhileACombo_PlaysDoNotMakeItBackstep()
        {
            Build(0f, -1.5f);
            Assert.AreEqual(Gatekeeper.FightPhase.Combo, _boss.Phase);
            float x0 = _boss.transform.position.x;

            for (int i = 0; i < 3; i++)
            {
                _boss.TryReceiveStrike(StrikeKind.Combo, 10, 10, _clock.Now, out StrikeOutcome _);
                RunUntil(_clock.Now + 0.1);
            }

            Assert.IsNull(_boss.ActiveStep);
            Assert.AreEqual(x0, _boss.transform.position.x, 0.01f);
        }

        [Test]
        public void ResetFight_GivesFullHealth_NotStarted_PatternsStartedOver()
        {
            Build(0f, -1.5f);
            _boss.Health.TakeDamage(120);
            GatekeeperPattern first;
            {
                var p = new GatekeeperPatternPicker(HitCountPicker.StableSeed(_boss.name));
                first = p.Pattern(p.Next());
            }

            _boss.ResetFight(new Vector3(0f, 0f, 0f));

            Assert.AreEqual(300, _boss.Health.Current);
            Assert.AreEqual(Gatekeeper.FightPhase.Waiting, _boss.Phase);
            Assert.IsFalse(_boss.FightStarted);
            Assert.AreEqual(first.Hits, _boss.NextPattern.Hits);
            Assert.AreEqual(0, _boss.LiveAttackCount);
        }

        // ---------- harness ----------

        private IncomingAttack HeavyOf()
        {
            for (int i = 0; i < _boss.LiveAttackCount; i++)
                if (_boss.KindOf(_boss.LiveAttackAt(i)) == GatekeeperHit.Heavy) return _boss.LiveAttackAt(i);
            Assert.Fail("no Heavy live");
            return null;
        }

        /// <summary>The boss at <paramref name="bossX"/>, the player at <paramref name="playerX"/>; with the fight started, the
        /// pattern 7 (Slash, Heavy) is forced and played until both hits are live.</summary>
        private void Build(float bossX, float playerX, bool startFight = true)
        {
            _clock = new FakeClock(100.0);
            GameObject player = Make("Player", playerX);
            _director = Make("Combat", 0f).AddComponent<CombatDirector>();
            Assign(_director, "judgementConfig", Load<CombatJudgementConfig>("Assets/_Project/Data/Attacks/CombatJudgementConfig.asset"));
            Assign(_director, "player", player.transform);
            _director.Initialize(_clock);
            _boss = Make("The Gatekeeper", bossX).AddComponent<Gatekeeper>();
            Assign(_boss, "attack", Load<AttackDefinition>(BOSS + "Attack_Gatekeeper_Slash.asset"));
            Assign(_boss, "thrust", Load<AttackDefinition>(BOSS + "Attack_Gatekeeper_Thrust.asset"));
            Assign(_boss, "dartsAttack", Load<AttackDefinition>(BOSS + "Attack_Gatekeeper_Darts.asset"));
            Assign(_boss, "heavy", Load<AttackDefinition>(BOSS + "Attack_Gatekeeper_Heavy.asset"));
            Assign(_boss, "rhythm", Load<EnemyRhythm>(BOSS + "Rhythm_Gatekeeper.asset"));
            Assign(_boss, "profile", Load<EnemyCombatProfile>(BOSS + "Enemy_Gatekeeper.asset"));
            Assign(_boss, "combat", _director);
            SetFloat(_boss, "leadTimeOverrideSeconds", 1.1f);
            Call(_boss, "Awake");
            Call(_boss, "OnEnable");
            Call(_boss, "Start");
            if (!startFight) return;
            _boss.ForceNextPattern(6);
            _boss.BeginFight();
            for (int i = 0; i < 60 * 8 && _boss.LiveAttackCount < 2; i++) Frame();
            Assert.AreEqual(2, _boss.LiveAttackCount, "Slash and Heavy are live");
        }

        private void RunUntil(double t)
        {
            while (_clock.Now + FRAME <= t) Frame();
        }

        private void Frame()
        {
            _clock.Now += FRAME;
            if (_boss.isActiveAndEnabled) Call(_boss, "Update");
            Call(_director, "Update");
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
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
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

        private static void SetFloat(Object target, string field, float value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).floatValue = value;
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
