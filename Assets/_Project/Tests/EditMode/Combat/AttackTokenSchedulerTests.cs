using System.Collections.Generic;
using NUnit.Framework;
using Sightless.Combat;
using Sightless.Enemies;

namespace Sightless.Tests.Combat
{
    /// <summary>
    /// DEV-07 S6/U1 (GDD 5.6 "Nhiều địch cùng lúc"): one enemy attacks at a time. With N ≥ 2 engaged enemies the turns
    /// come in blocks of 2N − 1: every enemy 1–2 turns (one random enemy 1, the others 2), the turns of one enemy next to
    /// each other, random order, a block never opens with the enemy that had the last turn. Gap 0.8 s + 0–0.4 s when the
    /// enemy changes, 0.8 s without jitter for two turns of one enemy; an enemy alone keeps its own rhythm.
    /// </summary>
    public class AttackTokenSchedulerTests
    {
        private const double GAP = 0.8;
        private const double JITTER = 0.4;
        private const double AHEAD = 0.1;
        private const double COMBO = 1.0; // Tell 1 to the combo's last T in the runs below
        private const double EPS = 1e-9;
        private const int SEED = 7;
        private const int TRIALS = 200;
        private const int LONG_RUN = 1000;

        private readonly object _a = "A";
        private readonly object _b = "B";
        private readonly object _c = "C";

        private static AttackTokenScheduler New(int seed = SEED) => new AttackTokenScheduler(GAP, JITTER, seed);

        /// <summary>Gives <paramref name="enemy"/> the turn with a combo whose last hit lands at <paramref name="lastT"/>.</summary>
        private static double Attack(AttackTokenScheduler s, object enemy, double now, double lastT)
        {
            Assert.IsTrue(s.TryTake(enemy, now, now + AHEAD, AHEAD, out double tell1), $"{enemy} should get the turn");
            s.Hold(enemy, lastT);
            return tell1;
        }

        /// <summary>One granted turn of a run.</summary>
        private struct Turn
        {
            public object Enemy;
            public double Tell1;
            public double PreviousLastT;
        }

        /// <summary>
        /// Runs turns with every enemy always ready until <paramref name="blocks"/> blocks are complete. Returns every
        /// turn; <paramref name="completed"/> receives each completed block.
        /// </summary>
        private static List<Turn> RunBlocks(object[] enemies, int seed, int blocks, List<List<object>> completed)
        {
            AttackTokenScheduler s = New(seed);
            foreach (object e in enemies) s.Engage(e);
            var turns = new List<Turn>();
            double now = 0.0, lastT = double.NegativeInfinity;
            while (completed.Count < blocks)
            {
                bool granted = false;
                foreach (object e in enemies)
                {
                    if (!s.TryTake(e, now, double.NaN, AHEAD, out double tell1)) continue;
                    turns.Add(new Turn { Enemy = e, Tell1 = tell1, PreviousLastT = lastT });
                    lastT = tell1 + COMBO;
                    s.Hold(e, lastT);
                    now = lastT;
                    if (s.BlockPosition == s.Block.Count) completed.Add(new List<object>(s.Block));
                    granted = true;
                    break;
                }
                Assert.IsTrue(granted, "someone always gets the turn");
            }
            return turns;
        }

        private static int LongestRun(List<Turn> turns)
        {
            int longest = 0, run = 0;
            for (int i = 0; i < turns.Count; i++)
            {
                run = i > 0 && ReferenceEquals(turns[i].Enemy, turns[i - 1].Enemy) ? run + 1 : 1;
                longest = System.Math.Max(longest, run);
            }
            return longest;
        }

        private static void AssertBlockShape(List<object> block, object[] enemies, string label)
        {
            Assert.AreEqual(2 * enemies.Length - 1, block.Count, $"{label}: 2N − 1 turns");
            int singles = 0;
            foreach (object e in enemies)
            {
                int first = block.IndexOf(e), last = block.LastIndexOf(e);
                Assert.GreaterOrEqual(first, 0, $"{label}: {e} has a turn");
                int count = last - first + 1;
                Assert.LessOrEqual(count, 2, $"{label}: {e} at most 2 turns");
                for (int i = first; i <= last; i++)
                    Assert.AreSame(e, block[i], $"{label}: the turns of {e} are next to each other");
                if (count == 1) singles++;
            }
            Assert.AreEqual(1, singles, $"{label}: exactly one enemy gets a single turn");
        }

        [TestCase(2)]
        [TestCase(3)]
        public void ThousandBlocks_2NMinus1Turns_Each1To2_Grouped_NoRunOver2(int count)
        {
            // Arrange
            object[] enemies = count == 2 ? new[] { _a, _b } : new[] { _a, _b, _c };
            var blocks = new List<List<object>>();

            // Act
            List<Turn> turns = RunBlocks(enemies, SEED, LONG_RUN, blocks);

            // Assert
            for (int i = 0; i < blocks.Count; i++) AssertBlockShape(blocks[i], enemies, $"block {i}");
            for (int i = 1; i < blocks.Count; i++)
                Assert.AreNotSame(blocks[i - 1][blocks[i - 1].Count - 1], blocks[i][0], $"block {i} opens with another enemy");
            Assert.AreEqual(AttackTokenScheduler.MAX_STREAK, LongestRun(turns), "double turns happen, never three");
        }

        [Test]
        public void ThreeEnemies_EveryPatternShowsUp()
        {
            var blocks = new List<List<object>>();
            RunBlocks(new[] { _a, _b, _c }, SEED, LONG_RUN, blocks);

            var patterns = new HashSet<string>();
            foreach (List<object> b in blocks) patterns.Add(string.Join("", b));

            // 3 choices of the single enemy × 6 orders of the three groups.
            Assert.AreEqual(18, patterns.Count, string.Join(", ", patterns));
        }

        [Test]
        public void TwoEnemies_BothSplitsShowUp()
        {
            var blocks = new List<List<object>>();
            RunBlocks(new[] { _a, _b }, SEED, LONG_RUN, blocks);

            int aSingle = 0, bSingle = 0;
            foreach (List<object> b in blocks)
            {
                if (b.IndexOf(_a) == b.LastIndexOf(_a)) aSingle++;
                else bSingle++;
            }

            Assert.Greater(aSingle, LONG_RUN / 4, "B 2 – A 1");
            Assert.Greater(bSingle, LONG_RUN / 4, "A 2 – B 1");
        }

        [Test]
        public void ManySeeds_TheRulesAlwaysHold()
        {
            object[] three = { _a, _b, _c };
            object[] two = { _a, _b };
            for (int seed = 0; seed < TRIALS; seed++)
            {
                var b3 = new List<List<object>>();
                var b2 = new List<List<object>>();
                List<Turn> t3 = RunBlocks(three, seed, 12, b3);
                List<Turn> t2 = RunBlocks(two, seed, 12, b2);
                Assert.LessOrEqual(LongestRun(t3), 2, $"seed {seed}");
                Assert.LessOrEqual(LongestRun(t2), 2, $"seed {seed}");
                foreach (List<object> b in b3) AssertBlockShape(b, three, $"seed {seed}");
                foreach (List<object> b in b2) AssertBlockShape(b, two, $"seed {seed}");
            }
        }

        [Test]
        public void Gaps_JitterOnlyWhenTheEnemyChanges()
        {
            // Arrange / Act
            var blocks = new List<List<object>>();
            List<Turn> turns = RunBlocks(new[] { _a, _b, _c }, SEED, 100, blocks);

            // Assert
            bool sawJitter = false;
            for (int i = 1; i < turns.Count; i++)
            {
                double gap = turns[i].Tell1 - turns[i].PreviousLastT;
                if (ReferenceEquals(turns[i].Enemy, turns[i - 1].Enemy))
                    Assert.AreEqual(GAP, gap, EPS, $"turn {i}: same enemy, 0.8 s, no jitter");
                else
                {
                    Assert.GreaterOrEqual(gap, GAP - EPS, $"turn {i}");
                    Assert.LessOrEqual(gap, GAP + JITTER + EPS, $"turn {i}");
                    sawJitter |= gap > GAP + 0.01;
                }
            }
            Assert.IsTrue(sawJitter);
        }

        [Test]
        public void TwoOrMore_TheTurnIgnoresTheEnemysOwnRhythm()
        {
            // Arrange: A and B engaged; B's own rhythm would wait until t = 20.
            AttackTokenScheduler s = New();
            s.Engage(_a);
            s.Engage(_b);

            // Act: whoever's turn it is attacks now.
            object first = s.TryTake(_a, 0.0, 20.0, AHEAD, out double tA) ? _a : null;
            double t = tA;
            if (first == null)
            {
                Assert.IsTrue(s.TryTake(_b, 0.0, 20.0, AHEAD, out t));
                first = _b;
            }

            // Assert
            Assert.IsTrue(s.DecidesTurns);
            Assert.AreEqual(AHEAD, t, EPS, $"{first} attacks at once, not at its rhythm's 20 s");
        }

        [Test]
        public void Alone_KeepsItsOwnRhythm_NoGapNoJitter()
        {
            AttackTokenScheduler s = New();
            Attack(s, _a, 0.0, 1.1);

            const double desired = 4.1; // its rhythm: 4 s after the last hit, minus the lead
            Assert.IsTrue(s.TryTake(_a, desired - AHEAD, desired, AHEAD, out double tell1));

            Assert.IsFalse(s.DecidesTurns);
            Assert.AreEqual(desired, tell1, EPS);
        }

        [Test]
        public void Alone_MayAttackAnyNumberOfTimesInARow()
        {
            AttackTokenScheduler s = New();
            Attack(s, _a, 0.0, 1.0);
            Attack(s, _a, 1.0, 2.0);

            Assert.IsTrue(s.TryTake(_a, 2.0, 2.0, AHEAD, out _));
        }

        [Test]
        public void OtherEnemy_WaitsForTheLastHitPlusGapAndJitter()
        {
            for (int seed = 0; seed < TRIALS; seed++)
            {
                // Arrange: A attacks alone, then B joins.
                AttackTokenScheduler s = New(seed);
                Attack(s, _a, 0.0, 10.0);
                s.Engage(_b);

                // Act
                Assert.IsFalse(s.TryTake(_b, 9.9, 9.0, AHEAD, out _), "A's last hit has not landed");
                bool bGot = s.TryTake(_b, 10.0, 9.0, AHEAD, out double tell1);

                // Assert: a new block never opens with A, who had the last turn.
                Assert.IsTrue(bGot, $"seed {seed}");
                Assert.GreaterOrEqual(tell1, 10.0 + GAP - EPS);
                Assert.LessOrEqual(tell1, 10.0 + GAP + JITTER + EPS);
            }
        }

        [Test]
        public void EnemyLeaving_StartsANewBlockForTheNewN()
        {
            for (int seed = 0; seed < TRIALS; seed++)
            {
                // Arrange: three enemies, one turn given.
                AttackTokenScheduler s = New(seed);
                s.Engage(_a);
                s.Engage(_b);
                s.Engage(_c);
                object first = null;
                double now = 0.0;
                foreach (object e in new[] { _a, _b, _c })
                    if (s.TryTake(e, now, double.NaN, AHEAD, out double t))
                    {
                        first = e;
                        s.Hold(e, t + COMBO);
                        now = t + COMBO;
                        break;
                    }
                Assert.IsNotNull(first);

                // Act: one of the others dies.
                object gone = ReferenceEquals(first, _c) ? _b : _c;
                s.Disengage(gone, now);
                object[] left = ReferenceEquals(gone, _b) ? new[] { _a, _c } : new[] { _a, _b };
                object next = null;
                foreach (object e in left)
                    if (s.TryTake(e, now, double.NaN, AHEAD, out _)) next = e;

                // Assert: a block of 3 for the two left.
                Assert.IsNotNull(next, $"seed {seed}");
                Assert.AreEqual(3, s.Block.Count, $"seed {seed}");
                CollectionAssert.DoesNotContain(s.Block, gone, $"seed {seed}");
                Assert.AreEqual(1, s.BlockPosition, $"seed {seed}");
                Assert.AreNotSame(first, s.Block[0], $"seed {seed}: the new block opens with another enemy");
            }
        }

        [Test]
        public void StaggeredHolder_GivesTheTurnBack_GapCountsFromTheStagger()
        {
            AttackTokenScheduler s = New();
            s.Engage(_a);
            s.Engage(_b);
            object holder = s.TryTake(_a, 0.0, double.NaN, AHEAD, out _) ? _a : _b;
            if (ReferenceEquals(holder, _b)) Assert.IsTrue(s.TryTake(_b, 0.0, double.NaN, AHEAD, out _));
            s.Hold(holder, 12.0);
            Assert.IsTrue(s.IsHolding(holder, 10.5));

            s.Release(holder, 10.5); // Perfect on its first hit: Stagger, the turn counts as done

            Assert.IsFalse(s.IsHolding(holder, 10.5));
            object next = s.Block[s.BlockPosition];
            Assert.IsTrue(s.TryTake(next, 10.5, double.NaN, AHEAD, out double tell1));
            Assert.GreaterOrEqual(tell1, 10.5 + GAP - EPS);
            Assert.LessOrEqual(tell1, 10.5 + GAP + JITTER + EPS);
        }

        [Test]
        public void Disengaged_NoLongerCountsTowardN()
        {
            AttackTokenScheduler s = New();
            s.Engage(_a);
            s.Engage(_b);
            s.Engage(_c);

            s.Disengage(_c, 0.0); // died

            Assert.AreEqual(2, s.EngagedCount);
            Assert.AreEqual(3, s.BlockSize);
            Assert.IsFalse(s.IsEngaged(_c));
        }

        [Test]
        public void SameSeed_SameTurnsAndTimes()
        {
            List<string> Run()
            {
                var order = new List<string>();
                foreach (Turn t in RunBlocks(new[] { _a, _b, _c }, SEED, 5, new List<List<object>>()))
                    order.Add($"{t.Enemy}@{t.Tell1:0.000}");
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
