using System.Collections.Generic;
using NUnit.Framework;
using Sightless.Combat;
using Sightless.Enemies;

namespace Sightless.Tests.Combat
{
    /// <summary>
    /// DEV-07 S6 (GDD 5.6 "Nhiều địch cùng lúc"): one enemy attacks at a time; another enemy's Tell 1 waits for the
    /// T of the last hit + 0.8 s + 0–0.4 s; random turns weighted toward the longest wait, never the same enemy twice
    /// while another waits; a staggered enemy gives the turn back; an enemy alone keeps its own rhythm.
    /// </summary>
    public class AttackTokenSchedulerTests
    {
        private const double GAP = 0.8;
        private const double JITTER = 0.4;
        private const double AHEAD = 0.1;
        private const double EPS = 1e-9;
        private const int SEED = 7;
        private const int TRIALS = 200;

        private readonly object _a = "A";
        private readonly object _b = "B";
        private readonly object _c = "C";

        private static AttackTokenScheduler New(int seed = SEED) => new AttackTokenScheduler(GAP, JITTER, seed);

        /// <summary>Gives <paramref name="enemy"/> the turn with a combo whose last hit lands at <paramref name="lastT"/>.</summary>
        private static void Attack(AttackTokenScheduler s, object enemy, double now, double lastT)
        {
            s.Request(enemy, now);
            Assert.IsTrue(s.TryTake(enemy, now, now + AHEAD, AHEAD, out _), $"{enemy} should get the turn");
            s.Hold(enemy, lastT);
        }

        [Test]
        public void Alone_KeepsItsOwnRhythm_NoGapNoJitter()
        {
            AttackTokenScheduler s = New();
            Attack(s, _a, 0.0, 1.1);

            const double desired = 4.1; // its rhythm: 4 s after the last hit, minus the lead
            s.Request(_a, desired - AHEAD);
            Assert.IsTrue(s.TryTake(_a, desired - AHEAD, desired, AHEAD, out double tell1));

            Assert.AreEqual(desired, tell1, EPS);
        }

        [Test]
        public void OtherEnemy_WaitsForTheLastHitPlusGapAndJitter()
        {
            AttackTokenScheduler s = New();
            Attack(s, _a, 0.0, 10.0);
            s.Request(_b, 9.0);

            Assert.IsFalse(s.TryTake(_b, 9.9, 9.0, AHEAD, out _), "A's last hit has not landed");
            Assert.IsTrue(s.TryTake(_b, 10.0, 9.0, AHEAD, out double tell1));

            Assert.GreaterOrEqual(tell1, 10.0 + GAP - EPS);
            Assert.LessOrEqual(tell1, 10.0 + GAP + JITTER + EPS);
        }

        [Test]
        public void SameEnemy_NeverTwiceInARow_WhileAnotherWaits()
        {
            for (int seed = 0; seed < TRIALS; seed++)
            {
                AttackTokenScheduler s = New(seed);
                Attack(s, _a, 0.0, 1.0);
                s.Request(_a, 0.5); // A waited longer
                s.Request(_b, 1.0);

                Assert.IsFalse(s.TryTake(_a, 1.0, 1.0, AHEAD, out _), $"seed {seed}");
                Assert.IsTrue(s.TryTake(_b, 1.0, 1.0, AHEAD, out _), $"seed {seed}");
            }
        }

        [Test]
        public void Pick_IsRandom_ButFavoursTheLongestWait()
        {
            int aWins = 0, bWins = 0;
            for (int seed = 0; seed < TRIALS; seed++)
            {
                AttackTokenScheduler s = New(seed);
                Attack(s, _c, 0.0, 5.0);
                s.Request(_a, 1.0);  // waited 4 s
                s.Request(_b, 4.9);  // waited 0.1 s
                if (s.TryTake(_a, 5.0, 5.0, AHEAD, out _)) aWins++;
                else if (s.TryTake(_b, 5.0, 5.0, AHEAD, out _)) bWins++;
            }

            Assert.AreEqual(TRIALS, aWins + bWins, "exactly one gets the turn");
            Assert.Greater(aWins, bWins, "the longer wait wins more often");
            Assert.Greater(bWins, 0, "but not always: no fixed order");
        }

        [Test]
        public void StaggeredHolder_GivesTheTurnBack_GapCountsFromTheStagger()
        {
            AttackTokenScheduler s = New();
            Attack(s, _a, 0.0, 12.0);
            s.Request(_b, 9.0);
            Assert.IsFalse(s.TryTake(_b, 10.5, 9.0, AHEAD, out _));

            s.Release(_a, 10.5); // Perfect on A's first hit: Stagger

            Assert.IsTrue(s.TryTake(_b, 10.5, 9.0, AHEAD, out double tell1));
            Assert.GreaterOrEqual(tell1, 10.5 + GAP - EPS);
            Assert.LessOrEqual(tell1, 10.5 + GAP + JITTER + EPS);
        }

        [Test]
        public void ReleasedWaiter_IsNoLongerWaiting()
        {
            AttackTokenScheduler s = New();
            s.Request(_a, 0.0);
            s.Release(_a, 0.0); // died while waiting
            Assert.IsFalse(s.IsWaiting(_a));
            Assert.AreEqual(0, s.WaitingCount);
        }

        [Test]
        public void SameSeed_SameTurnsAndTimes()
        {
            List<string> Run()
            {
                AttackTokenScheduler s = New(SEED);
                var order = new List<string>();
                double now = 0.0;
                object[] enemies = { _a, _b, _c };
                for (int round = 0; round < 12; round++)
                {
                    foreach (object e in enemies) s.Request(e, now);
                    foreach (object e in enemies)
                    {
                        if (!s.TryTake(e, now, now, AHEAD, out double tell1)) continue;
                        order.Add($"{e}@{tell1:0.000}");
                        now = tell1 + 1.0;      // the combo's last hit
                        s.Hold(e, now);
                        break;
                    }
                }
                return order;
            }

            CollectionAssert.AreEqual(Run(), Run());
        }

        [Test]
        public void Planner_PlanComboAt_UsesTheGrantedTell1_AndMovesTheRhythmOn()
        {
            var planner = new ComboPlanner(new[] { 0.5 }, 4.0, 1.0, AHEAD);
            planner.Start(3.0);
            Assert.IsFalse(planner.IsDue(1.8));
            Assert.IsTrue(planner.IsDue(1.9));

            var planned = new List<PlannedAttack>();
            double last = planner.PlanComboAt(5.0, planned);

            Assert.AreEqual(2, planned.Count);
            Assert.AreEqual(6.0, planned[0].ActiveTime, EPS);
            Assert.IsTrue(planned[0].PlaysTell1);
            Assert.AreEqual(6.5, planned[1].ActiveTime, EPS);
            Assert.AreEqual(1.5, planned[1].LeadFromTell1, EPS);
            Assert.AreEqual(6.5, last, EPS);
            Assert.AreEqual(6.5 + 4.0 - 1.0, planner.DesiredTell1, EPS);
        }
    }
}
