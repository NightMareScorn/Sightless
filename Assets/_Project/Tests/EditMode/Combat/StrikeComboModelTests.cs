using System.Collections.Generic;
using NUnit.Framework;
using Sightless.Combat;

namespace Sightless.Tests.Combat
{
    /// <summary>
    /// DEV-07: the player's Strike (GDD 2.5) — frame data at 60 fps, the 0.3 s chain window, one buffered
    /// press, air Strike, Counter with i-frames, and Dodge cancelling Recovery (plan Q4, Q6).
    /// </summary>
    public class StrikeComboModelTests
    {
        private const double T0 = 10.0;
        private const double FPS = 60.0;
        private const double WINDOW = 0.3;
        private const double EPS = 1e-9;

        private StrikeComboModel _model;
        private List<StrikeInfo> _started;
        private List<StrikeInfo> _active;
        private List<double> _dodges;

        [SetUp]
        public void SetUp()
        {
            _model = new StrikeComboModel(StrikeFrameData.GddDefault);
            _started = new List<StrikeInfo>();
            _active = new List<StrikeInfo>();
            _dodges = new List<double>();
            _model.Started += s => _started.Add(s);
            _model.ActiveStarted += s => _active.Add(s);
            _model.DodgeReleased += t => _dodges.Add(t);
        }

        private static double F(int frames) => frames / FPS;

        private void Ground(double t) => _model.Press(t, grounded: true, counterAvailable: false);
        private void Tick(double t) => _model.Tick(t, grounded: true, counterAvailable: false);

        // ---------- frame data ----------

        [TestCase(0, 6, 26)]
        [TestCase(1, 8, 31)]
        [TestCase(2, 11, 47)]
        public void ComboHit_ActiveAndRecoveryEnd_FollowTheFrameData(int hit, int activeFrame, int endFrame)
        {
            // Arrange: chain to the wanted hit, each press right when the previous one ends.
            double start = T0;
            for (int i = 0; i < hit; i++)
            {
                Ground(start);
                start += F(StrikeFrameData.GddDefault.Combo(i).TotalFrames);
                Tick(start);
            }

            // Act
            Ground(start);

            // Assert
            Assert.AreEqual(hit, _model.Current.ComboIndex);
            Assert.AreEqual(start + F(activeFrame), _model.Current.ActiveTime, EPS);
            Tick(start + F(activeFrame) - 0.001);
            Assert.AreEqual(StrikePhase.Startup, _model.Phase);
            Tick(start + F(activeFrame));
            Assert.AreEqual(StrikePhase.Active, _model.Phase);
            Tick(start + F(endFrame) - 0.001);
            Assert.AreEqual(StrikePhase.Recovery, _model.Phase);
            Tick(start + F(endFrame));
            Assert.AreEqual(StrikePhase.Idle, _model.Phase);
        }

        [Test]
        public void ActiveStarted_CarriesTheExactFirstActiveFrame_EvenOnALongFrame()
        {
            Ground(T0);
            Tick(T0 + 0.5);

            Assert.AreEqual(1, _active.Count);
            Assert.AreEqual(T0 + F(6), _active[0].ActiveTime, EPS);
            Assert.AreEqual(10, _active[0].Move.Damage);
        }

        // ---------- chaining ----------

        [Test]
        public void PressesWithinTheWindow_GoHit1Hit2Hit3_ThenBackToHit1()
        {
            double t = T0;
            var expected = new[] { 0, 1, 2, 0 };
            foreach (int hit in expected)
            {
                Ground(t);
                Assert.AreEqual(hit, _model.Current.ComboIndex);
                double end = t + F(_model.Current.Move.TotalFrames);
                Tick(end);
                t = end + WINDOW - 0.01;
            }
        }

        [Test]
        public void PressAfterTheWindow_StartsAgainAtHit1()
        {
            Ground(T0);
            Tick(T0 + F(26));
            Ground(T0 + F(26) + WINDOW + 0.01);
            Assert.AreEqual(0, _model.Current.ComboIndex);
        }

        [Test]
        public void PressDuringAStrike_IsBuffered_AndStartsTheNextHitWhenRecoveryEnds()
        {
            Ground(T0);
            Ground(T0 + F(2)); // in Startup
            Assert.IsTrue(_model.HasBufferedPress);

            Tick(T0 + 1.0);

            Assert.AreEqual(2, _started.Count);
            Assert.AreEqual(1, _started[1].ComboIndex);
            Assert.AreEqual(T0 + F(26), _started[1].StartTime, EPS);
        }

        [Test]
        public void OnlyOnePressIsBuffered()
        {
            Ground(T0);
            Ground(T0 + F(1));
            Ground(T0 + F(2));
            Ground(T0 + F(3));

            Tick(T0 + 2.0);

            Assert.AreEqual(2, _started.Count);
        }

        [Test]
        public void Mashing_ChainsHit1And2Within_TheOpeningOfPointSixSeconds()
        {
            // Plan Q2: with buffered presses, hit 2 is Active at 34/60 s and hit 3 at 68/60 s after the first press.
            Ground(T0);
            Ground(T0 + 0.05);
            Tick(T0 + F(27));
            Ground(T0 + F(27));
            Tick(T0 + 2.0);

            Assert.AreEqual(3, _active.Count);
            Assert.AreEqual(T0 + F(34), _active[1].ActiveTime, EPS);
            Assert.AreEqual(T0 + F(68), _active[2].ActiveTime, EPS);
            Assert.Less(_active[1].ActiveTime - T0, 0.6);
            Assert.Greater(_active[2].ActiveTime - T0, 0.6);
        }

        // ---------- air ----------

        [Test]
        public void AirStrike_Uses6_5_12_For10_AndDoesNotChain()
        {
            _model.Press(T0, grounded: false, counterAvailable: false);
            Assert.AreEqual(StrikeKind.Air, _model.Current.Kind);
            Assert.AreEqual(T0 + F(6), _model.Current.ActiveTime, EPS);
            Assert.AreEqual(10, _model.Current.Move.Damage);
            Assert.IsFalse(_model.BlocksGroundMovement);

            _model.Tick(T0 + F(23), grounded: false, counterAvailable: false);
            Assert.AreEqual(StrikePhase.Idle, _model.Phase);

            Ground(T0 + F(23) + 0.05);
            Assert.AreEqual(0, _model.Current.ComboIndex, "air Strike does not count as hit 1");
        }

        // ---------- Counter ----------

        [Test]
        public void Counter_Uses3_5_14_For35_WithIFramesForTheWholeMove()
        {
            _model.Press(T0, grounded: true, counterAvailable: true);

            Assert.AreEqual(StrikeKind.Counter, _model.Current.Kind);
            Assert.AreEqual(35, _model.Current.Move.Damage);
            Assert.AreEqual(T0 + F(3), _model.Current.ActiveTime, EPS);
            Assert.IsTrue(_model.IsInvulnerable);
            _model.Tick(T0 + F(22) - 0.001, true, true);
            Assert.IsTrue(_model.IsInvulnerable, "still in Recovery");
            _model.Tick(T0 + F(22), true, true);
            Assert.IsFalse(_model.IsInvulnerable);
        }

        [Test]
        public void Counter_WorksInTheAir()
        {
            _model.Press(T0, grounded: false, counterAvailable: true);
            Assert.AreEqual(StrikeKind.Counter, _model.Current.Kind);
        }

        [Test]
        public void ComboHits_AreNotInvulnerable()
        {
            Ground(T0);
            Assert.IsFalse(_model.IsInvulnerable);
            Assert.IsTrue(_model.BlocksGroundMovement);
        }

        [Test]
        public void AfterACounter_TheComboRestartsAtHit1()
        {
            Ground(T0);
            Tick(T0 + F(26));
            _model.Press(T0 + F(26) + 0.05, grounded: true, counterAvailable: true);
            _model.Tick(T0 + 1.0, true, false);

            Ground(T0 + 1.0);
            Assert.AreEqual(0, _model.Current.ComboIndex);
        }

        [Test]
        public void BufferedPress_BecomesACounter_WhenATargetIsStaggeredByThen()
        {
            Ground(T0);
            Ground(T0 + F(1));
            _model.Tick(T0 + 1.0, grounded: true, counterAvailable: true);

            Assert.AreEqual(StrikeKind.Counter, _started[1].Kind);
        }

        // ---------- Dodge ----------

        [Test]
        public void Dodge_InRecovery_CancelsIt_AndDropsTheBufferedPress()
        {
            Ground(T0);
            Ground(T0 + F(1));
            Tick(T0 + F(12)); // Recovery starts at 11/60

            Assert.AreEqual(StrikeDodgeResult.CancelledRecovery, _model.PressDodge(T0 + F(12)));
            Assert.AreEqual(StrikePhase.Idle, _model.Phase);
            Tick(T0 + 1.0);
            Assert.AreEqual(1, _started.Count);
        }

        [TestCase(1)]
        [TestCase(3)]
        public void Dodge_InStartup_CancelsTheStrikeBeforeItHits(int frame)
        {
            // Arrange
            Ground(T0);
            Tick(T0 + F(frame));

            // Act
            StrikeDodgeResult result = _model.PressDodge(T0 + F(frame));

            // Assert
            Assert.AreEqual(StrikeDodgeResult.CancelledStartup, result);
            Assert.AreEqual(StrikePhase.Idle, _model.Phase);
            Tick(T0 + 1.0);
            Assert.AreEqual(0, _active.Count, "no Active, no damage");
            Assert.AreEqual(0, _dodges.Count, "the roll starts at once, nothing is deferred");
        }

        [TestCase(7)]
        [TestCase(9)]
        public void Dodge_InActive_IsDeferredToTheEndOfActive(int frame)
        {
            // Arrange
            Ground(T0);
            Tick(T0 + F(frame));

            // Act
            StrikeDodgeResult result = _model.PressDodge(T0 + F(frame));

            // Assert
            Assert.AreEqual(StrikeDodgeResult.Deferred, result);
            Assert.AreEqual(StrikePhase.Active, _model.Phase);
            Tick(T0 + 1.0);
            Assert.AreEqual(1, _dodges.Count);
            Assert.AreEqual(T0 + F(11), _dodges[0], EPS);
            Assert.AreEqual(1, _active.Count, "the Strike hits before the roll");
            Assert.AreEqual(StrikePhase.Idle, _model.Phase, "no Recovery after the deferred roll");
        }

        [Test]
        public void StrikePressed_WhileDodging_IsIgnored_AndTheModelStaysIdle()
        {
            // Arrange: a roll is running (GDD 2.5, T1: no Strike phase during a roll).
            _model.SetDodging(true, T0);

            // Act
            bool accepted = _model.Press(T0 + 0.05, grounded: true, counterAvailable: false);
            _model.SetDodging(true, T0 + 0.1);
            Tick(T0 + 0.1);

            // Assert
            Assert.IsFalse(accepted);
            Assert.AreEqual(StrikePhase.Idle, _model.Phase);
            Assert.AreEqual(0, _started.Count);
        }

        [TestCase(2)] // Startup
        [TestCase(7)] // Active
        [TestCase(12)] // Recovery
        public void DodgeStartingMidStrike_CancelsTheMoveAtOnce(int frame)
        {
            // Arrange
            Ground(T0);
            Ground(T0 + F(1)); // buffered
            Tick(T0 + F(frame));
            int activeBefore = _active.Count;

            // Act: the motor starts a roll from another path (e.g. a hard-landing dodge).
            _model.SetDodging(true, T0 + F(frame));
            Tick(T0 + 1.0);

            // Assert
            Assert.AreEqual(StrikePhase.Idle, _model.Phase);
            Assert.AreEqual(activeBefore, _active.Count, "no further Active after the roll began");
            Assert.AreEqual(1, _started.Count, "the buffered press is dropped");
        }

        [Test]
        public void DodgeAllowedOrReleased_MarksTheModelDodging_UntilTheMotorSaysItEnded()
        {
            // Arrange
            Ground(T0);
            Tick(T0 + F(7));
            _model.PressDodge(T0 + F(7)); // Active: deferred

            // Act
            Tick(T0 + F(11));
            bool duringRoll = _model.Press(T0 + F(12), grounded: true, counterAvailable: false);
            _model.SetDodging(false, T0 + 0.5); // roll over
            bool afterRoll = _model.Press(T0 + 0.5, grounded: true, counterAvailable: false);

            // Assert
            Assert.IsFalse(duringRoll);
            Assert.IsTrue(afterRoll);
            Assert.AreEqual(StrikePhase.Startup, _model.Phase);
        }

        [Test]
        public void Dodge_WhenIdle_IsFree()
        {
            Assert.AreEqual(StrikeDodgeResult.Free, _model.PressDodge(T0));
        }

        [Test]
        public void Dodge_BreaksTheCombo()
        {
            Ground(T0);
            Tick(T0 + F(12));
            _model.PressDodge(T0 + F(12));

            Ground(T0 + F(12) + 0.1);
            Assert.AreEqual(0, _model.Current.ComboIndex);
        }

        // ---------- walking cancels Recovery (GDD 2.5, DEV-07 V3) ----------

        [Test]
        public void Move_InRecovery_CancelsIt_ComboRestartsAtHit1()
        {
            // Arrange: hit 1 (6/5/15), Recovery from 11/60 to 26/60.
            Ground(T0);
            Tick(T0 + F(12));
            Assert.AreEqual(StrikePhase.Recovery, _model.Phase);

            // Act
            bool cancelled = _model.CancelRecoveryByMove(T0 + F(12));

            // Assert
            Assert.IsTrue(cancelled);
            Assert.AreEqual(StrikePhase.Idle, _model.Phase);
            Assert.IsFalse(_model.BlocksGroundMovement, "walks at once");
            Ground(T0 + F(13)); // well inside the 0.3 s chain window
            Assert.AreEqual(0, _model.Current.ComboIndex, "the combo restarts at hit 1");
        }

        [Test]
        public void Move_InRecovery_DropsTheBufferedPress()
        {
            Ground(T0);
            Ground(T0 + F(2)); // buffered
            Tick(T0 + F(12));

            Assert.IsTrue(_model.CancelRecoveryByMove(T0 + F(12)));
            Tick(T0 + F(40));

            Assert.AreEqual(1, _started.Count, "the buffered hit 2 never starts");
            Assert.IsFalse(_model.HasBufferedPress);
        }

        [TestCase(0)] // first Startup frame
        [TestCase(3)] // Startup
        [TestCase(6)] // first Active frame
        [TestCase(9)] // Active
        public void Move_InStartupOrActive_DoesNothing(int frame)
        {
            Ground(T0);
            Tick(T0 + F(frame));
            StrikePhase before = _model.Phase;

            bool cancelled = _model.CancelRecoveryByMove(T0 + F(frame));

            Assert.IsFalse(cancelled);
            Assert.AreEqual(before, _model.Phase);
            Assert.IsTrue(_model.BlocksGroundMovement, "still standing still, facing locked");
        }

        [Test]
        public void MoveHeldFromBeforeTheStrike_StartupAndActiveRun_RecoveryEndsTheMomentItBegins()
        {
            // Arrange: A/D held the whole time: the binder calls it every frame (60 fps).
            Ground(T0);
            double cancelledAt = double.NaN;

            // Act
            for (int frame = 0; frame <= 30 && double.IsNaN(cancelledAt); frame++)
            {
                double t = T0 + F(frame);
                if (_model.CancelRecoveryByMove(t)) cancelledAt = t;
                Tick(t);
            }

            // Assert
            Assert.AreEqual(1, _active.Count, "Active ran: the hit still lands");
            Assert.AreEqual(T0 + F(11), cancelledAt, EPS, "cancelled on the first frame of Recovery");
            Assert.AreEqual(StrikePhase.Idle, _model.Phase);
        }

        [Test]
        public void Move_InCounterRecoveryOnTheGround_CancelsIt_AndEndsTheIFrames()
        {
            // Counter 3/5/14: Recovery from 8/60.
            _model.Press(T0, grounded: true, counterAvailable: true);
            Tick(T0 + F(9));
            Assert.AreEqual(StrikeKind.Counter, _model.Current.Kind);
            Assert.AreEqual(StrikePhase.Recovery, _model.Phase);

            Assert.IsTrue(_model.CancelRecoveryByMove(T0 + F(9)));
            Assert.AreEqual(StrikePhase.Idle, _model.Phase);
            Assert.IsFalse(_model.IsInvulnerable);
        }

        [Test]
        public void Move_InAirStrikeRecovery_DoesNothing()
        {
            // Air 6/5/12: Recovery from 11/60; an air Strike never locks walking anyway.
            _model.Press(T0, grounded: false, counterAvailable: false);
            _model.Tick(T0 + F(12), grounded: false, counterAvailable: false);
            Assert.AreEqual(StrikePhase.Recovery, _model.Phase);

            Assert.IsFalse(_model.CancelRecoveryByMove(T0 + F(12)));
            Assert.AreEqual(StrikePhase.Recovery, _model.Phase);
        }

        [Test]
        public void Move_WhenIdle_DoesNothing()
        {
            Assert.IsFalse(_model.CancelRecoveryByMove(T0));
            Assert.AreEqual(StrikePhase.Idle, _model.Phase);
        }
    }
}
