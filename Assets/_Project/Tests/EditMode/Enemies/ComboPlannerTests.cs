using System.Collections.Generic;
using NUnit.Framework;
using Sightless.Enemies;

namespace Sightless.Tests.Enemies
{
    /// <summary>
    /// DEV-07: the shared enemy rhythm (GDD 5.6) and how a Stagger moves it. The Saber Bandit combo is two
    /// slashes 0.5 s apart with one Tell 1 (user decision Q11, 08/12).
    /// </summary>
    public class ComboPlannerTests
    {
        private const double LEAD = 1.0;
        private const double AHEAD = 0.1;
        private const double INTERVAL = 4.0;
        private const double GAP = 0.5;
        private const double T0 = 12.0;
        private const double EPS = 1e-9;

        private ComboPlanner _saber;
        private List<PlannedAttack> _out;

        [SetUp]
        public void SetUp()
        {
            _saber = new ComboPlanner(new[] { GAP }, INTERVAL, LEAD, AHEAD);
            _saber.Start(T0);
            _out = new List<PlannedAttack>();
        }

        [Test]
        public void Combo_IsNotPlanned_BeforeTheLookahead()
        {
            Assert.IsFalse(_saber.TryPlanCombo(T0 - LEAD - AHEAD - 0.01, _out));
            Assert.IsEmpty(_out);
        }

        [Test]
        public void SaberCombo_TwoSlashesHalfASecondApart_OneTell1()
        {
            Assert.IsTrue(_saber.TryPlanCombo(T0 - LEAD - AHEAD, _out));

            Assert.AreEqual(2, _out.Count);
            Assert.AreEqual(T0, _out[0].ActiveTime, EPS);
            Assert.AreEqual(T0 + GAP, _out[1].ActiveTime, EPS);
            Assert.IsTrue(_out[0].PlaysTell1);
            Assert.IsFalse(_out[1].PlaysTell1, "one Tell 1 for the whole combo");
            Assert.IsFalse(_out[0].IsLastHit);
            Assert.IsTrue(_out[1].IsLastHit);
            Assert.AreEqual(LEAD, _out[0].LeadFromTell1, EPS);
            Assert.AreEqual(LEAD + GAP, _out[1].LeadFromTell1, EPS);
        }

        [Test]
        public void NextCombo_ComesOneIntervalAfterTheLastSlash()
        {
            _saber.TryPlanCombo(T0 - LEAD - AHEAD, _out);
            Assert.AreEqual(T0 + GAP + INTERVAL, _saber.NextOpener, EPS);
        }

        [Test]
        public void SingleAttack_IsItsOwnLastHit()
        {
            var spear = new ComboPlanner(new double[0], INTERVAL, LEAD, AHEAD);
            spear.Start(T0);
            spear.TryPlanCombo(T0 - LEAD, _out);

            Assert.AreEqual(1, _out.Count);
            Assert.IsTrue(_out[0].IsLastHit);
            Assert.IsTrue(_out[0].PlaysTell1);
        }

        [Test]
        public void ComboWhoseTell1IsAlreadyPast_IsSkippedWhole()
        {
            // Arrange: a hitch; the first call comes 50 ms after the combo's Tell 1 was due.
            double late = T0 - LEAD + 0.05;

            // Act
            bool planned = _saber.TryPlanCombo(late, _out);

            // Assert: neither slash is played, the next combo keeps the rhythm.
            Assert.IsFalse(planned);
            Assert.IsEmpty(_out);
            Assert.AreEqual(T0 + GAP + INTERVAL, _saber.NextOpener, EPS);
        }

        [Test]
        public void BossPerfectThatCutsTheCombo_RestsOneIntervalAfterTheStagger()
        {
            // Arrange: the combo is planned, the first slash gets a Perfect at T0 from an enemy whose Perfect cuts the
            // combo (no ordinary enemy any more since DEV-28; the planner still supports it).
            _saber.TryPlanCombo(T0 - LEAD - AHEAD, _out);
            var vulnerability = new EnemyVulnerability(new DamageWindowSettings(true, 1.0f, 1.0f, 0.6f));

            // Act
            PerfectReaction reaction = vulnerability.OnPerfect(T0, isLastHit: _out[0].IsLastHit);
            _saber.OnStagger(T0 + reaction.StaggerSeconds, comboInterrupted: reaction.CutsCombo);

            // Assert
            Assert.IsTrue(reaction.CutsCombo);
            Assert.AreEqual(1.0, reaction.StaggerSeconds, EPS);
            Assert.AreEqual(T0 + 1.0 + INTERVAL, _saber.NextOpener, EPS);
        }

        [Test]
        public void StaggerThatDroppedNothing_KeepsTheRhythm()
        {
            _saber.TryPlanCombo(T0 - LEAD - AHEAD, _out);
            double next = _saber.NextOpener;

            _saber.OnStagger(T0 + GAP + 1.0, comboInterrupted: false);

            Assert.AreEqual(next, _saber.NextOpener, EPS);
        }

        [Test]
        public void StaggerThatWouldHideTheNextTell1_PushesTheComboBack()
        {
            var fast = new ComboPlanner(new double[0], 1.0, LEAD, AHEAD);
            fast.Start(T0);
            fast.TryPlanCombo(T0 - LEAD - AHEAD, _out); // next opener at T0 + 1.0

            fast.OnStagger(T0 + 1.0, comboInterrupted: false);

            Assert.AreEqual(T0 + 1.0 + LEAD + AHEAD, fast.NextOpener, EPS);
        }

        [Test]
        public void DelayUntil_PushesTheNextTell1_PastTheHold()
        {
            double held = T0 + 3.0;

            _saber.DelayUntil(held);

            Assert.AreEqual(held, _saber.DesiredTell1, EPS);
        }

        [Test]
        public void DelayUntil_KeepsALaterRhythm()
        {
            _saber.DelayUntil(T0 - 5.0);

            Assert.AreEqual(T0 - LEAD, _saber.DesiredTell1, EPS);
        }

        // ---------- DEV-28: a varying number of hits per combo ----------

        [TestCase(0.5, 1)]
        [TestCase(0.5, 3)]
        [TestCase(0.6, 2)]
        [TestCase(0.6, 3)]
        public void VaryingCombo_HitsAreOneGapApart_OneTell1_LastHitIsTheLast(double gap, int hits)
        {
            // Arrange
            var planner = new ComboPlanner(new HitCountPicker(hits, hits, null, 0), gap, INTERVAL, LEAD, AHEAD);
            planner.Start(T0);

            // Act
            planner.TryPlanCombo(T0 - LEAD - AHEAD, _out);

            // Assert
            Assert.AreEqual(hits, _out.Count);
            for (int i = 0; i < hits; i++)
            {
                Assert.AreEqual(T0 + i * gap, _out[i].ActiveTime, EPS);
                Assert.AreEqual(i == 0, _out[i].PlaysTell1, "one Tell 1 for the whole combo");
                Assert.AreEqual(i == hits - 1, _out[i].IsLastHit);
                Assert.AreEqual(hits, _out[i].ComboHits);
            }
            Assert.AreEqual(T0 + (hits - 1) * gap + INTERVAL, planner.NextOpener, EPS);
        }

        [Test]
        public void EachCombo_DrawsItsOwnHits_AndPlanComboAtReturnsItsRealLastT()
        {
            // Arrange: 1, 3, 2 hits.
            var planner = new ComboPlanner(new HitCountPicker(1, 3, new[] { 1, 3, 2 }, 0), GAP, INTERVAL, LEAD, AHEAD);
            planner.Start(T0);
            var lasts = new List<double>();
            var counts = new List<int>();

            // Act
            double tell1 = T0 - LEAD;
            for (int c = 0; c < 3; c++)
            {
                _out.Clear();
                counts.Add(planner.NextComboHits);
                double last = planner.PlanComboAt(tell1, _out);
                lasts.Add(last);
                Assert.AreEqual(_out[_out.Count - 1].ActiveTime, last, EPS);
                tell1 = planner.DesiredTell1;
            }

            // Assert
            CollectionAssert.AreEqual(new[] { 1, 3, 2 }, counts);
            Assert.AreEqual(T0, lasts[0], EPS);
            Assert.AreEqual(T0 + INTERVAL + 2 * GAP, lasts[1], EPS);
            Assert.AreEqual(lasts[1] + INTERVAL + GAP, lasts[2], EPS);
        }

        [Test]
        public void SkippedCombo_MovesOnByItsOwnSpan()
        {
            // Arrange: the skipped combo has 3 hits, the one after it 1.
            var planner = new ComboPlanner(new HitCountPicker(1, 3, new[] { 3, 1 }, 0), GAP, INTERVAL, LEAD, AHEAD);
            planner.Start(T0);

            // Act: a hitch past its Tell 1.
            bool planned = planner.TryPlanCombo(T0 - LEAD + 0.05, _out);

            // Assert
            Assert.IsFalse(planned);
            Assert.AreEqual(T0 + 2 * GAP + INTERVAL, planner.NextOpener, EPS);
            Assert.AreEqual(1, planner.NextComboHits);
        }
    }
}
