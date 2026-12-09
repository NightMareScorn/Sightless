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
        public void SaberPerfectOnTheFirstSlash_DropsTheSecond_AndRestsOneIntervalAfterTheStagger()
        {
            // Arrange: the combo is planned, the first slash gets a Perfect at T0.
            _saber.TryPlanCombo(T0 - LEAD - AHEAD, _out);
            var vulnerability = new EnemyVulnerability(DamageWindowSettings.GddDefault);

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
    }
}
