using System.Collections.Generic;
using NUnit.Framework;
using Sightless.Combat;
using Sightless.Enemies;

namespace Sightless.Tests.Enemies
{
    /// <summary>
    /// DEV-07 U1 (GDD 5.6): the per-frame turn logic of the standing enemies, run frame by frame for two or three enemies
    /// on their real rhythms (4 s between combos, Tell 1 1.0 s before T). With two or more always-ready enemies the
    /// turns, not the rhythms, decide who attacks, so one enemy really gets two turns in a row (playtest 3: H6, J8, J9
    /// were strict rotation because only one enemy was ever due at a time).
    /// </summary>
    public class EnemyTurnsTests
    {
        private const double LEAD = 1.0;
        private const double AHEAD = 0.1;
        private const double INTERVAL = 4.0;
        private const double FIRST_T = 2.0;
        private const double FRAME = 1.0 / 60.0;
        private const double GAP = 0.8;
        private const double JITTER = 0.4;
        private const double EPS = 1e-6;
        private const int SEED = 3;

        private sealed class Fighter
        {
            public string Name;
            public ComboPlanner Planner;
            public bool InRange = true;
            /// <summary>No frame runs while staggered (RhythmEnemy.Update returns early).</summary>
            public double StaggerEnd = double.NegativeInfinity;
            public override string ToString() => Name;
        }

        private struct Combo
        {
            public Fighter Who;
            public double Tell1;
            public double LastT;
        }

        private static Fighter Saber() => Make("Saber", new[] { 0.5 });
        private static Fighter Spear() => Make("Spear", new double[0]);
        private static Fighter Darts() => Make("Darts", new double[0]);

        private static Fighter Make(string name, double[] gaps)
        {
            var planner = new ComboPlanner(gaps, INTERVAL, LEAD, AHEAD);
            planner.Start(FIRST_T);
            return new Fighter { Name = name, Planner = planner };
        }

        /// <summary>Runs every fighter's frame from <paramref name="from"/> to <paramref name="to"/> and returns the combos planned.</summary>
        private static List<Combo> Run(AttackTokenScheduler turns, IList<Fighter> fighters, double from, double to,
            List<Combo> into = null)
        {
            into ??= new List<Combo>();
            var output = new List<PlannedAttack>();
            for (double now = from; now < to; now += FRAME)
                foreach (Fighter f in fighters)
                {
                    if (now < f.StaggerEnd) continue;
                    output.Clear();
                    if (EnemyTurns.Step(turns, f, f.Planner, now, AHEAD, f.InRange, output) != EnemyTurnStep.Planned) continue;
                    into.Add(new Combo
                    {
                        Who = f,
                        Tell1 = output[0].ActiveTime - LEAD,
                        LastT = output[output.Count - 1].ActiveTime,
                    });
                }
            return into;
        }

        private static int LongestRun(List<Combo> combos)
        {
            int longest = 0, run = 0;
            for (int i = 0; i < combos.Count; i++)
            {
                run = i > 0 && combos[i].Who == combos[i - 1].Who ? run + 1 : 1;
                longest = System.Math.Max(longest, run);
            }
            return longest;
        }

        [Test]
        public void TwoReadyEnemies_GetRealDoubleTurns_NeverThree()
        {
            // Arrange
            var turns = new AttackTokenScheduler(GAP, JITTER, SEED);
            var fighters = new List<Fighter> { Saber(), Spear() };

            // Act: two minutes of frames.
            List<Combo> combos = Run(turns, fighters, 0.0, 120.0);

            // Assert
            Assert.AreEqual(2, LongestRun(combos), "one enemy sometimes attacks twice in a row, never three times");
        }

        [Test]
        public void ThreeReadyEnemies_DoubleTurnsNeverThree_EveryoneAttacks()
        {
            // Arrange
            var turns = new AttackTokenScheduler(GAP, JITTER, SEED);
            var fighters = new List<Fighter> { Saber(), Spear(), Darts() };

            // Act
            List<Combo> combos = Run(turns, fighters, 0.0, 120.0);

            // Assert
            Assert.AreEqual(2, LongestRun(combos));
            Assert.GreaterOrEqual(combos.Count, 30);
            foreach (Fighter f in fighters)
                Assert.GreaterOrEqual(combos.FindAll(c => c.Who == f).Count, 8, f.Name);
        }

        [Test]
        public void SeveralEnemies_NextTurnComesAfterTheGap_NotOnTheOwnRhythm()
        {
            // Arrange
            var turns = new AttackTokenScheduler(GAP, JITTER, SEED);
            var fighters = new List<Fighter> { Saber(), Spear() };

            // Act
            List<Combo> combos = Run(turns, fighters, 0.0, 60.0);

            // Assert: never overlapping, 0.8 s (+0–0.4 s when the enemy changes) plus at most a frame and the lookahead.
            for (int i = 1; i < combos.Count; i++)
            {
                double gap = combos[i].Tell1 - combos[i - 1].LastT;
                bool same = combos[i].Who == combos[i - 1].Who;
                Assert.GreaterOrEqual(gap, GAP - EPS, $"combo {i}");
                Assert.LessOrEqual(gap, GAP + (same ? 0.0 : JITTER) + AHEAD + FRAME + EPS, $"combo {i}: {combos[i].Who}");
            }
        }

        [Test]
        public void FirstCombo_KeepsTheFirstDelay()
        {
            var turns = new AttackTokenScheduler(GAP, JITTER, SEED);
            List<Combo> combos = Run(turns, new List<Fighter> { Saber(), Spear() }, 0.0, 10.0);

            Assert.GreaterOrEqual(combos[0].Tell1, FIRST_T - LEAD - EPS);
        }

        [Test]
        public void Alone_KeepsItsOwnRhythm()
        {
            // Arrange
            var turns = new AttackTokenScheduler(GAP, JITTER, SEED);

            // Act
            List<Combo> combos = Run(turns, new List<Fighter> { Saber() }, 0.0, 30.0);

            // Assert: last slash to the next opener = 4 s.
            Assert.Greater(combos.Count, 3);
            for (int i = 1; i < combos.Count; i++)
                Assert.AreEqual(combos[i - 1].LastT + INTERVAL, combos[i].Tell1 + LEAD, EPS, $"combo {i}");
        }

        [Test]
        public void OutOfRange_LeavesTheTurns_TheOthersStillAttack_AndItComesBack()
        {
            // Arrange
            var turns = new AttackTokenScheduler(GAP, JITTER, SEED);
            Fighter darts = Darts();
            var fighters = new List<Fighter> { Saber(), Spear(), darts };
            List<Combo> combos = Run(turns, fighters, 0.0, 20.0);

            // Act: the player walks beyond 10 u for 30 s, then comes back.
            darts.InRange = false;
            int before = combos.Count;
            Run(turns, fighters, 20.0, 50.0, combos);
            int dartsWhileFar = 0;
            for (int i = before + 1; i < combos.Count; i++) // the combo already planned at 20 s may still be the Darts'
                if (combos[i].Who == darts) dartsWhileFar++;
            bool engagedWhileFar = turns.IsEngaged(darts);
            darts.InRange = true;
            int back = combos.Count;
            Run(turns, fighters, 50.0, 70.0, combos);

            // Assert
            Assert.AreEqual(0, dartsWhileFar, "no throw beyond 10 u");
            Assert.IsFalse(engagedWhileFar, "not one of the N while out of range");
            Assert.Greater(combos.Count - before, 10, "the other two keep attacking");
            Assert.IsTrue(combos.GetRange(back, combos.Count - back).Exists(c => c.Who == darts), "throws again once back");
        }

        [Test]
        public void PerfectOnHit1OfTheFirstOfTwoTurns_SameEnemyStillGetsTheNextTurn_AfterTheStagger()
        {
            // Arrange: Saber + Spear, frame by frame until the Saber starts the first of its two turns of a block.
            const double STAGGER = 1.0;
            var turns = new AttackTokenScheduler(GAP, JITTER, SEED);
            Fighter saber = Saber();
            var fighters = new List<Fighter> { saber, Spear() };
            var combos = new List<Combo>();
            double now = 0.0;
            bool found = false;
            while (!found && now < 120.0)
            {
                int count = combos.Count;
                Run(turns, fighters, now, now + FRAME, combos);
                now += FRAME;
                found = combos.Count > count && combos[count].Who == saber && turns.DecidesTurns
                        && turns.BlockPosition < turns.Block.Count && ReferenceEquals(turns.Block[turns.BlockPosition], saber);
            }
            Assert.IsTrue(found, "the Saber never starts a double turn");
            Combo first = combos[combos.Count - 1];
            double hit1 = first.Tell1 + LEAD;
            Run(turns, fighters, now, hit1, combos);
            int before = combos.Count;

            // Act: Perfect on hit 1 (as RhythmEnemy.BeginStagger: Stagger, combo dropped, turn given back).
            saber.StaggerEnd = hit1 + STAGGER;
            saber.Planner.OnStagger(saber.StaggerEnd, comboInterrupted: true);
            turns.Release(saber, hit1);
            turns.RestUntil(saber, saber.StaggerEnd);
            Assert.AreSame(saber, turns.NextInBlock, "a Stagger keeps the block");
            Run(turns, fighters, hit1, hit1 + 6.0, combos);

            // Assert
            Assert.Greater(combos.Count, before);
            Combo next = combos[before];
            Assert.AreSame(saber, next.Who, "the block said Saber Saber: its second turn is not lost");
            Assert.AreEqual(saber.StaggerEnd + GAP, next.Tell1, FRAME + EPS, "Tell 1 = end of the Stagger + the gap");
        }

        [TestCase(1)]
        [TestCase(3)]
        public void Turn_IsHeldUntilTheTOfTheLastHitActuallyPlanned(int hits)
        {
            // Arrange: DEV-28, a Saber whose next combo has <hits> slashes 0.5 s apart.
            var turns = new AttackTokenScheduler(GAP, JITTER, SEED);
            var saber = new Fighter
            {
                Name = "Saber",
                Planner = new ComboPlanner(new HitCountPicker(hits, hits, null, 0), 0.5, INTERVAL, LEAD, AHEAD),
            };
            saber.Planner.Start(FIRST_T);

            // Act
            List<Combo> combos = Run(turns, new[] { saber }, 0.0, FIRST_T);

            // Assert
            Assert.AreEqual(1, combos.Count);
            double lastT = combos[0].LastT;
            Assert.AreEqual(combos[0].Tell1 + LEAD + (hits - 1) * 0.5, lastT, EPS);
            Assert.IsTrue(turns.IsHolding(saber, lastT - EPS), "held until its last hit");
            Assert.IsFalse(turns.IsHolding(saber, lastT + EPS));
        }
    }
}
