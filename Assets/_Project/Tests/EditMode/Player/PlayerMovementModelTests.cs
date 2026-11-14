using NUnit.Framework;
using Sightless.Player;
using UnityEngine;

namespace Sightless.Tests.Player
{
    /// <summary>
    /// DEV-02: movement rules against GDD 2.1 (run, jump, fall) and GDD 2.8 (coyote time,
    /// jump buffer). Uses the default config values; ground is a flat floor at y = 0.
    /// </summary>
    public class PlayerMovementModelTests
    {
        private const float DT = 1f / 60f; // project Fixed Timestep
        private const int MAX_STEPS = 600;

        private PlayerMovementConfig _config;
        private PlayerMovementModel _model;
        private float _y;
        private int _groundJumps;
        private int _airJumps;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<PlayerMovementConfig>();
            _model = new PlayerMovementModel(_config);
            _model.ResetState(grounded: true);
            _model.Jumped += isAir => { if (isAir) _airJumps++; else _groundJumps++; };
            _y = 0f;
            _groundJumps = 0;
            _airJumps = 0;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_config);

        // ---------- helpers ----------

        private static MovementInput In(float moveX = 0f, bool press = false, bool held = false) =>
            new MovementInput { MoveX = moveX, JumpPressed = press, JumpHeld = held };

        /// <summary>One step over a flat floor at y = 0.</summary>
        private void StepOnFloor(MovementInput input)
        {
            Vector2 d = _model.Tick(input, DT);
            _y += d.y;
            bool grounded = _y <= 0f && d.y <= 0f;
            if (grounded) _y = 0f;
            _model.ApplyCollisions(new MoveResult { Grounded = grounded });
        }

        /// <summary>One step with no ground anywhere (walked off a ledge, or mid-air).</summary>
        private void StepInAir(MovementInput input)
        {
            _model.Tick(input, DT);
            _model.ApplyCollisions(new MoveResult { Grounded = false });
        }

        // ---------- run (GDD 2.1) ----------

        [Test]
        public void GroundRun_FromRest_ReachesTopSpeedAfter0075Seconds()
        {
            for (int i = 0; i < 4; i++) StepOnFloor(In(moveX: 1f));
            Assert.Less(_model.Velocity.x, _config.MaxRunSpeed, "not yet at top speed after 4 steps (0.067 s)");

            StepOnFloor(In(moveX: 1f));
            Assert.AreEqual(_config.MaxRunSpeed, _model.Velocity.x, 1e-4f, "top speed after 5 steps (0.083 s)");
        }

        [Test]
        public void GroundRun_ReleaseAtTopSpeed_StopsWithin005Seconds()
        {
            for (int i = 0; i < 10; i++) StepOnFloor(In(moveX: 1f));

            StepOnFloor(In());
            StepOnFloor(In());
            Assert.Greater(_model.Velocity.x, 0f);
            StepOnFloor(In());
            Assert.AreEqual(0f, _model.Velocity.x, 1e-4f, "stopped after 3 steps (0.05 s)");
        }

        [Test]
        public void GroundRun_ReverseDirection_UsesDeceleration()
        {
            for (int i = 0; i < 10; i++) StepOnFloor(In(moveX: 1f));

            StepOnFloor(In(moveX: -1f));

            float expected = _config.MaxRunSpeed - _config.GroundDeceleration * DT;
            Assert.AreEqual(expected, _model.Velocity.x, 1e-4f);
            Assert.AreEqual(-1, _model.FacingDirection);
        }

        [Test]
        public void AirRelease_AtTopSpeed_KeepsMomentum()
        {
            for (int i = 0; i < 10; i++) StepOnFloor(In(moveX: 1f));
            StepInAir(In(moveX: 1f)); // walked off a ledge

            for (int i = 0; i < 6; i++) StepInAir(In());

            float expected = _config.MaxRunSpeed - _config.AirDeceleration * 6 * DT;
            Assert.AreEqual(expected, _model.Velocity.x, 1e-3f, "air deceleration 40 u/s² keeps most speed");
        }

        // ---------- jump (GDD 2.1) ----------

        [Test]
        public void ConfigFormulas_MatchTechDoc()
        {
            Assert.AreEqual(48.48f, _config.Gravity, 0.01f, "g = 2h / t²");
            Assert.AreEqual(18.42f, _config.JumpVelocity, 0.01f, "v0 = 2h / t");
        }

        [Test]
        public void FullJump_ButtonHeld_ReachesConfiguredHeight()
        {
            float peak = 0f;
            int peakStep = 0;
            StepOnFloor(In(press: true, held: true));
            for (int step = 2; step < MAX_STEPS && !_model.IsGrounded; step++)
            {
                StepOnFloor(In(held: true));
                if (_y > peak) { peak = _y; peakStep = step; }
            }

            Assert.AreEqual(1, _groundJumps);
            // Apex hang adds ~0.04 u and ~0.04 s on top of the formula values.
            Assert.That(peak, Is.InRange(_config.JumpHeight, _config.JumpHeight + 0.1f), "apex height");
            Assert.That(peakStep * DT, Is.InRange(_config.JumpTimeToApex - DT, _config.JumpTimeToApex + 0.06f), "time to apex");
            Assert.IsTrue(_model.IsGrounded, "landed again");
        }

        [Test]
        public void EarlyRelease_RisingJump_CutsUpwardSpeedTo45Percent()
        {
            StepOnFloor(In(press: true, held: true));
            float before = _model.Velocity.y;

            StepOnFloor(In(held: false));

            float expected = before * _config.JumpCutMultiplier - _config.Gravity * DT;
            Assert.AreEqual(expected, _model.Velocity.y, 1e-3f);
        }

        [Test]
        public void EarlyRelease_ShortTap_LowerApexThanFullJump()
        {
            StepOnFloor(In(press: true, held: true));
            float peak = 0f;
            for (int i = 0; i < MAX_STEPS && !_model.IsGrounded; i++)
            {
                StepOnFloor(In(held: false));
                peak = Mathf.Max(peak, _y);
            }

            Assert.Less(peak, _config.JumpHeight * 0.5f);
        }

        [Test]
        public void DoubleJump_AtApex_AddsDoubleJumpHeight()
        {
            StepOnFloor(In(press: true, held: true));
            while (_model.Velocity.y > 0f) StepOnFloor(In(held: true));
            float firstApex = _y;

            StepOnFloor(In(press: true, held: true));
            float peak = _y;
            for (int i = 0; i < MAX_STEPS && !_model.IsGrounded; i++)
            {
                StepOnFloor(In(held: true));
                peak = Mathf.Max(peak, _y);
            }

            Assert.AreEqual(1, _airJumps);
            Assert.That(peak - firstApex, Is.InRange(_config.DoubleJumpHeight, _config.DoubleJumpHeight + 0.1f));
        }

        [Test]
        public void DoubleJump_SecondAirPress_DoesNothing()
        {
            StepOnFloor(In(press: true, held: true));
            StepOnFloor(In(held: true));
            StepOnFloor(In(press: true, held: true)); // double jump
            StepOnFloor(In(held: true));
            float vyBefore = _model.Velocity.y;

            StepOnFloor(In(press: true, held: true)); // no jumps left

            Assert.AreEqual(1, _airJumps);
            Assert.Less(_model.Velocity.y, vyBefore, "only gravity acted");
            Assert.AreEqual(0, _model.AirJumpsRemaining);
        }

        [Test]
        public void Landing_AfterDoubleJump_RefillsAirJump()
        {
            StepOnFloor(In(press: true, held: true));
            StepOnFloor(In(press: true, held: true));
            Assert.AreEqual(0, _model.AirJumpsRemaining);

            for (int i = 0; i < MAX_STEPS && !_model.IsGrounded; i++) StepOnFloor(In());

            Assert.IsTrue(_model.IsGrounded);
            Assert.AreEqual(_config.AirJumps, _model.AirJumpsRemaining);
        }

        // ---------- fall (GDD 2.1) ----------

        [Test]
        public void ApexHang_ButtonReleasedSlowerThan2_HalvesGravity()
        {
            // GDD 2.1: "apex hang × 0.5 khi |vy| < 2 u/s" — no jump-held condition.
            _model.ResetState(grounded: false);

            StepInAir(In(held: false));

            float expected = -_config.Gravity * _config.ApexHangGravityMultiplier * DT;
            Assert.AreEqual(expected, _model.Velocity.y, 1e-4f);
        }

        [Test]
        public void ApexHang_ButtonHeldSlowerThan2_HalvesGravity()
        {
            _model.ResetState(grounded: false);

            StepInAir(In(held: true));

            float expected = -_config.Gravity * _config.ApexHangGravityMultiplier * DT;
            Assert.AreEqual(expected, _model.Velocity.y, 1e-4f);
        }

        [Test]
        public void Fall_FasterThan2_UsesHeavierGravity()
        {
            _model.ResetState(grounded: false);
            for (int i = 0; i < MAX_STEPS && _model.Velocity.y > -_config.ApexHangSpeedThreshold; i++)
                StepInAir(In());
            float vy1 = _model.Velocity.y;

            StepInAir(In(held: true)); // held makes no difference outside the hang band

            float expected = vy1 - _config.Gravity * _config.FallGravityMultiplier * DT;
            Assert.AreEqual(expected, _model.Velocity.y, 1e-3f);
        }

        [Test]
        public void Fall_LongDrop_CapsAtMaxFallSpeed()
        {
            _model.ResetState(grounded: false);
            for (int i = 0; i < 120; i++) StepInAir(In());

            Assert.AreEqual(-_config.MaxFallSpeed, _model.Velocity.y, 1e-4f);
        }

        // ---------- coyote time and jump buffer (GDD 2.8) ----------

        [TestCase(5, false, false, TestName = "Coyote_Press0083sAfterLeavingGround_GroundJump")]
        [TestCase(7, false, true, TestName = "Coyote_Press0117sAfterLeavingGround_AirJumpInstead")]
        [TestCase(7, true, false, TestName = "Coyote_NearHazardPress0117s_GroundJump")]
        [TestCase(8, true, true, TestName = "Coyote_NearHazardPress0133s_AirJumpInstead")]
        public void Coyote_PressAfterWalkingOffLedge(int airborneTicksAtPress, bool nearHazard, bool expectAirJump)
        {
            _model.NearHazard = nearHazard;
            StepInAir(In()); // the step that walks off the ledge (tick still grounded)
            for (int i = 1; i < airborneTicksAtPress; i++) StepInAir(In());

            StepInAir(In(press: true, held: true));

            Assert.AreEqual(expectAirJump ? 0 : 1, _groundJumps, "ground jumps");
            Assert.AreEqual(expectAirJump ? 1 : 0, _airJumps, "air jumps");
        }

        [TestCase(5, true, TestName = "JumpBuffer_Press0100sBeforeJumpTick_JumpsOnLanding")]
        [TestCase(8, false, TestName = "JumpBuffer_Press0150sBeforeJumpTick_NoJump")]
        public void JumpBuffer_PressBeforeLanding(int airStepsAfterPress, bool expectJump)
        {
            StepInAir(In(press: true, held: true)); // ground jump
            StepInAir(In(press: true, held: true)); // double jump, none left
            StepInAir(In(press: true, held: true)); // buffered press
            for (int i = 0; i < airStepsAfterPress - 1; i++) StepInAir(In(held: true));
            _model.Tick(In(held: true), DT);
            _model.ApplyCollisions(new MoveResult { Grounded = true }); // lands

            StepInAir(In(held: true)); // jump would fire on this tick

            Assert.AreEqual(expectJump ? 2 : 1, _groundJumps);
        }
    }
}
