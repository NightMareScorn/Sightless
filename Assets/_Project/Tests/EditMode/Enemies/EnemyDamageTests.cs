using System.Collections.Generic;
using NUnit.Framework;
using Sightless.Combat;
using Sightless.Enemies;
using UnityEngine;

namespace Sightless.Tests.Enemies
{
    /// <summary>
    /// DEV-07 V1: an enemy is dead inside the call that brings its health to 0, so nothing else in the same frame reaches
    /// it, whichever runs first: the reflected darts arriving or the player's Strike becoming Active.
    /// Playtest log: "reflected darts hit for 15" was followed by a "[Strike] … guarded (0)" line for the same thrower.
    /// </summary>
    public class EnemyDamageTests
    {
        private const int THROWER_HEALTH = 25;
        private const int DARTS_DAMAGE = 15;
        private const int HIT1_DAMAGE = 10;
        private const double T0 = 10.0;
        private const double FRAME = 1.0 / 60.0;
        private const float REACH = 1.5f;
        private const float HEIGHT = 2f;

        /// <summary>A Strike target on top of an <see cref="EnemyDamage"/>, recording what it reported.</summary>
        private sealed class Target : IStrikeTarget
        {
            public readonly EnemyDamage Damage =
                new EnemyDamage(new EnemyHealth(THROWER_HEALTH), new EnemyVulnerability(DamageWindowSettings.GddDefault));
            public readonly List<StrikeOutcome> Reported = new List<StrikeOutcome>();
            public System.Action OnStrikeLanded;

            public string DisplayName => "Dart Thrower";
            public Vector2 Position => new Vector2(1f, 0f);
            public float BodyHalfWidth => 0.4f;
            public float BodyHeight => 1.8f;
            public bool IsAlive => !Damage.IsDead;
            public bool CanBeCountered(double t) => IsAlive && Damage.Vulnerability.CanBeCounteredAt(t);

            public bool TryReceiveStrike(StrikeKind kind, int damage, int ordinaryDamage, double activeTime,
                out StrikeOutcome outcome)
            {
                if (!Damage.TryStrike(kind, damage, ordinaryDamage, activeTime, out outcome)) return false;
                Reported.Add(outcome);
                OnStrikeLanded?.Invoke();
                return true;
            }

            public bool Darts(double now)
            {
                if (!Damage.TryTakeDirect(DARTS_DAMAGE, now, out StrikeOutcome o)) return false;
                Reported.Add(o);
                return true;
            }
        }

        private static StrikeInfo Combo1(double activeTime) =>
            new StrikeInfo(StrikeKind.Combo, 0, StrikeFrameData.GddDefault.Combo(0), activeTime - 4 * FRAME, activeTime, true);

        private static int Strike(IReadOnlyList<IStrikeTarget> targets, double activeTime) =>
            StrikeReach.StrikeAll(targets, new List<IStrikeTarget>(), Vector2.zero, 1, REACH, HEIGHT, Combo1(activeTime),
                HIT1_DAMAGE);

        /// <summary>A thrower already hit once by its darts (10 health left) and staggered by them.</summary>
        private static Target WoundedAndStaggered()
        {
            var t = new Target();
            Assert.IsTrue(t.Darts(T0 - 2.0));
            t.Damage.Vulnerability.OnPerfect(T0 - FRAME, isLastHit: true);
            t.Reported.Clear();
            Assert.AreEqual(THROWER_HEALTH - DARTS_DAMAGE, t.Damage.Health.Current);
            return t;
        }

        [Test]
        public void DartsKill_ThenStrikeActiveSameFrame_StrikeDoesNothing()
        {
            Target t = WoundedAndStaggered();

            Assert.IsTrue(t.Darts(T0));
            Assert.IsTrue(t.Damage.IsDead, "dead inside the damage call");
            Assert.IsFalse(t.IsAlive);

            int landed = Strike(new IStrikeTarget[] { t }, T0);

            Assert.AreEqual(0, landed, "a dead target is not struck");
            Assert.AreEqual(1, t.Reported.Count, "only the darts are reported: no guarded/connect line");
            Assert.IsTrue(t.Reported[0].IsDirect);
            Assert.IsTrue(t.Reported[0].Killed);
            Assert.IsFalse(t.Damage.Vulnerability.CounterUsed, "the skipped Strike changed nothing");
        }

        [Test]
        public void StrikeKills_ThenDartsArriveSameFrame_DartsDoNothing()
        {
            Target t = WoundedAndStaggered();

            int landed = Strike(new IStrikeTarget[] { t }, T0);
            Assert.AreEqual(1, landed);
            Assert.IsTrue(t.Damage.IsDead);

            Assert.IsFalse(t.Darts(T0), "the darts reach a dead thrower: nothing");
            Assert.AreEqual(1, t.Reported.Count);
            Assert.IsFalse(t.Reported[0].IsDirect);
            Assert.IsTrue(t.Reported[0].Killed);
            Assert.AreEqual(0, t.Damage.Health.Current);
        }

        [Test]
        public void TargetKilledDuringTheSameStrike_IsSkippedAndNotCounted()
        {
            // The first target's hit leads to the second's death before its turn in the loop (same frame).
            var first = new Target();
            Target second = WoundedAndStaggered();
            first.Damage.Vulnerability.OnPerfect(T0 - FRAME, isLastHit: true);
            first.OnStrikeLanded = () => second.Darts(T0);

            int landed = Strike(new IStrikeTarget[] { first, second }, T0);

            Assert.AreEqual(1, landed);
            Assert.AreEqual(1, second.Reported.Count, "only the darts that killed it");
            Assert.IsTrue(second.Reported[0].IsDirect);
        }

        [Test]
        public void DirectDamage_IsNeverReportedAsGuarded()
        {
            var t = new Target();
            Assert.IsTrue(t.Darts(T0));
            StrikeOutcome o = t.Reported[0];
            Assert.AreEqual(VulnerabilityState.Normal, o.State);
            Assert.IsFalse(o.Guarded);
            Assert.AreEqual(DARTS_DAMAGE, o.Damage);
            StringAssert.DoesNotContain("guarded", o.ToString());
            StringAssert.Contains("15 dmg", o.ToString());
        }

        [Test]
        public void DirectKill_SaysKilled()
        {
            Target t = WoundedAndStaggered();
            t.Darts(T0);
            Assert.AreEqual("10 dmg (not a Strike), killed", t.Reported[0].ToString());
        }

        [Test]
        public void StrikeOutsideAWindow_TakesNormalDamage_OnAnOrdinaryEnemy()
        {
            var t = new Target();
            Assert.AreEqual(1, Strike(new IStrikeTarget[] { t }, T0));
            Assert.IsFalse(t.Reported[0].Guarded);
            Assert.AreEqual(HIT1_DAMAGE, t.Reported[0].Damage);
            Assert.AreEqual(THROWER_HEALTH - HIT1_DAMAGE, t.Damage.Health.Current);
            Assert.AreEqual("10 dmg in Normal", t.Reported[0].ToString());
        }

        [Test]
        public void StrikeOutsideAWindow_IsGuarded_WhenTheEnemyGuards()
        {
            var t = new Target();
            t.Damage.Vulnerability.Settings = DamageWindowSettings.GddDefault.WithGuardsOutsideWindows(true);
            Assert.AreEqual(1, Strike(new IStrikeTarget[] { t }, T0));
            Assert.IsTrue(t.Reported[0].Guarded);
            Assert.AreEqual(0, t.Reported[0].Damage);
            Assert.AreEqual(THROWER_HEALTH, t.Damage.Health.Current);
            Assert.AreEqual("guarded (0)", t.Reported[0].ToString());
        }

        [Test]
        public void ReflectedDarts_DealFifteen_AndAreNeverGuarded_EvenOnAGuardingEnemy()
        {
            var t = new Target();
            t.Damage.Vulnerability.Settings = DamageWindowSettings.GddDefault.WithGuardsOutsideWindows(true);
            Assert.IsTrue(t.Darts(T0));
            Assert.AreEqual(DARTS_DAMAGE, t.Reported[0].Damage);
            Assert.IsFalse(t.Reported[0].Guarded);
        }
    }
}
