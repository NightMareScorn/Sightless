using System.Collections.Generic;
using NUnit.Framework;
using Sightless.Combat;
using Sightless.Enemies;

namespace Sightless.Tests.Combat
{
    /// <summary>
    /// DEV-07 S6/T3 (GDD 5.6 "Nhiều địch cùng lúc"): one enemy attacks at a time; another enemy's Tell 1 waits for the
    /// T of the last hit + 0.8 s + 0–0.4 s; random turns, at most 2 in a row for one enemy, every enemy at least once
    /// in every 2N − 1 turns; a staggered enemy gives the turn back; an enemy alone keeps its own rhythm.
    /// </summary>
    public class AttackTokenSchedulerTests
    {
        private const double GAP = 0.8;
        private const double JITTER = 0.4;
        private const double AHEAD = 0.1;
        private const double EPS = 1e-9;
        private const int SEED = 7;
        private const int TRIALS = 200;
        private const int LONG_RUN = 1000;

        private readonly object _a = "A";
        private readonly object _b = "B";
        private readonly object _c = "C";

        private static AttackTokenScheduler New(int seed = SEED) => new AttackTokenScheduler(GAP, JITTER, seed);

        /// <summary>Gives <paramref name="enemy"/> the turn with a combo whose last hit lands at <paramref name="lastT"/>.</summary>
        private static void Attack(AttackTokenScheduler s, object enemy, double now, double lastT)
        {
            s.Request(enemy);
            Assert.IsTrue(s.TryTake(enemy, now, now + AHEAD, AHEAD, out _), $"{enemy} should get the turn");
            s.Hold(enemy, lastT);
        }

        [Test]
        public void Alone_KeepsItsOwnRhythm_NoGapNoJitter()
        {
            AttackTokenScheduler s = New();
            Attack(s, _a, 0.0, 1.1);

            const double desired = 4.1; // its rhythm: 4 s after the last hit, minus the lead
            s.Request(_a);
            Assert.IsTrue(s.TryTake(_a, desired - AHEAD, desired, AHEAD, out double tell1));

            Assert.AreEqual(desired, tell1, EPS);
        }

        [Test]
        public void OtherEnemy_WaitsForTheLastHitPlusGapAndJitter()
        {
            AttackTokenScheduler s = New();
            Attack(s, _a, 0.0, 10.0);
            s.Request(_b);

            Assert.IsFalse(s.TryTake(_b, 9.9, 9.0, AHEAD, out _), "A's last hit has not landed");
            Assert.IsTrue(s.TryTake(_b, 10.0, 9.0, AHEAD, out double tell1));

            Assert.GreaterOrEqual(tell1, 10.0 + GAP - EPS);
            Assert.LessOrEqual(tell1, 10.0 + GAP + JITTER + EPS);
        }

        /// <summary>
        /// Runs <paramref name="turns"/> turns with every enemy always waiting and returns who got each turn.
        /// </summary>
        private static List<object> RunTurns(object[] enemies, int seed, int turns)
        {
            AttackTokenScheduler s = New(seed);
            var order = new List<object>();
            double now = 0.0;
            while (order.Count < turns)
            {
                foreach (object e in enemies) s.Request(e);
                bool granted = false;
                foreach (object e in enemies)
                {
                    if (!s.TryTake(e, now, now, AHEAD, out double tell1)) continue;
                    order.Add(e);
                    now = tell1 + 1.0; // the combo's last hit
                    s.Hold(e, now);
                    granted = true;
                    break;
                }
                Assert.IsTrue(granted, "someone always gets the turn");
            }
            return order;
        }

        private static int LongestRun(List<object> order)
        {
            int longest = 0, run = 0;
            for (int i = 0; i < order.Count; i++)
            {
                run = i > 0 && ReferenceEquals(order[i], order[i - 1]) ? run + 1 : 1;
                longest = System.Math.Max(longest, run);
            }
            return longest;
        }

        private static void AssertEveryWindowHasEveryone(List<object> order, object[] enemies, string label)
        {
            int window = 2 * enemies.Length - 1;
            for (int start = 0; start + window <= order.Count; start++)
                foreach (object e in enemies)
                {
                    bool found = false;
                    for (int i = start; i < start + window && !found; i++) found = ReferenceEquals(order[i], e);
                    Assert.IsTrue(found, $"{label}: {e} missing from turns {start}..{start + window - 1}");
                }
        }

        [TestCase(2)]
        [TestCase(3)]
        public void ThousandTurns_NoRunLongerThan2_EveryoneIn2NMinus1_AndRunsOf2Happen(int count)
        {
            // Arrange
            object[] enemies = count == 2 ? new[] { _a, _b } : new[] { _a, _b, _c };

            // Act
            List<object> order = RunTurns(enemies, SEED, LONG_RUN);

            // Assert
            Assert.LessOrEqual(LongestRun(order), AttackTokenScheduler.MAX_STREAK);
            Assert.AreEqual(2, LongestRun(order), "one enemy sometimes attacks twice in a row");
            AssertEveryWindowHasEveryone(order, enemies, $"{count} enemies");
        }

        [Test]
        public void ManySeeds_TheRulesAlwaysHold()
        {
            object[] three = { _a, _b, _c };
            object[] two = { _a, _b };
            for (int seed = 0; seed < TRIALS; seed++)
            {
                List<object> o3 = RunTurns(three, seed, 60);
                List<object> o2 = RunTurns(two, seed, 60);
                Assert.LessOrEqual(LongestRun(o3), 2, $"seed {seed}");
                Assert.LessOrEqual(LongestRun(o2), 2, $"seed {seed}");
                AssertEveryWindowHasEveryone(o3, three, $"seed {seed}");
                AssertEveryWindowHasEveryone(o2, two, $"seed {seed}");
            }
        }

        [Test]
        public void SameEnemy_CanGetTheTurnAgain_WhileAnotherWaits()
        {
            // Arrange / Act: A attacked once; A and B wait. Over many seeds A sometimes goes again.
            int aAgain = 0, bNext = 0;
            for (int seed = 0; seed < TRIALS; seed++)
            {
                AttackTokenScheduler s = New(seed);
                Attack(s, _a, 0.0, 1.0);
                s.Request(_a);
                s.Request(_b);
                if (s.TryTake(_a, 1.0, 1.0, AHEAD, out _)) aAgain++;
                else if (s.TryTake(_b, 1.0, 1.0, AHEAD, out _)) bNext++;
            }

            // Assert
            Assert.AreEqual(TRIALS, aAgain + bNext, "exactly one gets the turn");
            Assert.Greater(aAgain, 0, "no ban on a second turn in a row");
            Assert.Greater(bNext, 0, "random, not fixed");
        }

        [Test]
        public void ThirdTurnInARow_IsRefused_WhileAnotherWaits()
        {
            for (int seed = 0; seed < TRIALS; seed++)
            {
                // Arrange: A had two turns in a row.
                AttackTokenScheduler s = New(seed);
                Attack(s, _a, 0.0, 1.0);
                Attack(s, _a, 1.0, 2.0);
                s.Request(_b);
                s.Request(_a);

                // Act / Assert
                Assert.IsFalse(s.TryTake(_a, 2.0, 2.0, AHEAD, out _), $"seed {seed}");
                Assert.IsTrue(s.TryTake(_b, 2.0, 2.0, AHEAD, out _), $"seed {seed}");
            }
        }

        [Test]
        public void Alone_MayAttackAnyNumberOfTimesInARow()
        {
            // Arrange
            AttackTokenScheduler s = New();
            Attack(s, _a, 0.0, 1.0);
            Attack(s, _a, 1.0, 2.0);

            // Act
            s.Request(_a);
            bool third = s.TryTake(_a, 2.0, 2.0, AHEAD, out _);

            // Assert
            Assert.IsTrue(third);
        }

        [Test]
        public void EnemyAboutToMissTheWindow_IsForced()
        {
            for (int seed = 0; seed < TRIALS; seed++)
            {
                // Arrange: three engaged; C has not had a turn in the last 4 (window 2N − 1 = 5).
                AttackTokenScheduler s = New(seed);
                s.Request(_c);
                s.Release(_c, 0.0); // engaged, not waiting (e.g. out of range)
                Attack(s, _a, 0.0, 1.0);
                Attack(s, _b, 2.0, 3.0);
                Attack(s, _a, 4.0, 5.0);
                Attack(s, _b, 6.0, 7.0);
                Assert.AreEqual(4, s.TurnsSince(_c));

                // Act
                s.Request(_a);
                s.Request(_b);
                s.Request(_c);

                // Assert
                Assert.IsTrue(s.TryTake(_c, 8.0, 8.0, AHEAD, out _), $"seed {seed}");
            }
        }

        [Test]
        public void Disengaged_NoLongerCountsTowardN()
        {
            // Arrange
            AttackTokenScheduler s = New();
            s.Request(_a);
            s.Request(_b);
            s.Request(_c);

            // Act
            s.Disengage(_c, 0.0); // died

            // Assert
            Assert.AreEqual(2, s.EngagedCount);
            Assert.AreEqual(3, s.FairnessWindow);
            Assert.IsFalse(s.IsWaiting(_c));
        }

        [Test]
        public void StaggeredHolder_GivesTheTurnBack_GapCountsFromTheStagger()
        {
            AttackTokenScheduler s = New();
            Attack(s, _a, 0.0, 12.0);
            s.Request(_b);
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
            s.Request(_a);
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
                    foreach (object e in enemies) s.Request(e);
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
