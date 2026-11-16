using NUnit.Framework;
using Sightless.Player;
using UnityEngine;

namespace Sightless.Tests.Player
{
    /// <summary>
    /// DEV-03: roll and air-dash (GDD 2.2), hard landing, drop-through and ledge climb
    /// (GDD 2.1), against the default config. Ground is a flat floor at y = 0; positions
    /// fed back to the model are tracked here from the returned displacements.
    /// </summary>
    public class PlayerMovementModelActionTests
    {
        private const float DT = 1f / 60f; // project Fixed Timestep
        private const int MAX_STEPS = 600;
        private const int ROLL_STEPS = 18;        // 0.3 s
        private const int ROLL_IFRAME_STEPS = 12; // 0.2 s
        private const int DASH_STEPS = 9;         // 0.15 s
        private const int DASH_IFRAME_STEPS = 7;  // 0.12 s rounds down to 7 steps (0.117 s)
        private const int COOLDOWN_STEPS = 21;    // 0.35 s
        private const int STUN_STEPS = 15;        // 0.25 s
        private const int CLIMB_STEPS = 12;       // 0.2 s
        private const int DROP_STEPS = 12;        // 0.2 s
        private const int HOLD_STEPS = 18;        // 0.3 s hold to drop through (GDD 2.9)
        private const int ROLL_CANCEL_OPEN_STEP = 14; // first step starting at >= 0.3 × (1 - 0.33) = 0.201 s

        private PlayerMovementConfig _config;
        private PlayerMovementModel _model;
        private Vector2 _pos;
        private bool _floorIsOneWay;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<PlayerMovementConfig>();
            _model = new PlayerMovementModel(_config);
            _model.ResetState(grounded: true);
            _pos = Vector2.zero;
            _floorIsOneWay = false;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_config);

        // ---------- helpers ----------

        private static MovementInput In(float moveX = 0f, bool jump = false, bool held = false,
            bool dodge = false, bool down = false) =>
            new MovementInput { MoveX = moveX, JumpPressed = jump, JumpHeld = held, DodgePressed = dodge, DownHeld = down };

        /// <summary>One step over a flat floor at y = 0; returns the displacement.</summary>
        private Vector2 Step(MovementInput input)
        {
            Vector2 d = _model.Tick(input, DT);
            _pos += d;
            bool grounded = _pos.y <= 0f && d.y <= 0f;
            if (grounded) _pos.y = 0f;
            _model.ApplyCollisions(new MoveResult { Position = _pos, Grounded = grounded, GroundIsOneWay = grounded && _floorIsOneWay });
            return d;
        }

        /// <summary>One step with no ground anywhere.</summary>
        private Vector2 StepInAir(MovementInput input)
        {
            Vector2 d = _model.Tick(input, DT);
            _pos += d;
            _model.ApplyCollisions(new MoveResult { Position = _pos, Grounded = false });
            return d;
        }

        private void StartAirborneAt(float y)
        {
            _pos = new Vector2(0f, y);
            _model.ResetState(grounded: false);
        }

        // ---------- roll (GDD 2.2) ----------

        [Test]
        public void Roll_OnGround_Covers4UnitsIn03Seconds()
        {
            float x = Step(In(dodge: true)).x;
            Assert.AreEqual(MovementAction.Roll, _model.CurrentAction);

            for (int i = 1; i < ROLL_STEPS; i++) x += Step(In()).x;
            Assert.AreEqual(_config.RollDistance, x, 1e-3f, "4 u");
            Assert.AreEqual(MovementAction.Roll, _model.CurrentAction, "still rolling through step 18");

            Step(In());
            Assert.AreEqual(MovementAction.None, _model.CurrentAction, "roll over after 0.3 s");
        }

        [Test]
        public void Roll_IFrames_First02SecondsOnly()
        {
            Step(In(dodge: true));
            for (int i = 1; i < ROLL_IFRAME_STEPS; i++) Step(In());
            Assert.IsTrue(_model.IsInvulnerable, "invulnerable through 0.2 s");

            Step(In());
            Assert.IsFalse(_model.IsInvulnerable, "vulnerable after 0.2 s");
            Assert.AreEqual(MovementAction.Roll, _model.CurrentAction);
            Assert.IsTrue(_model.PassesThroughEnemies, "passes through enemies for the whole roll");
        }

        [Test]
        public void Roll_NoInput_GoesFacingDirection_InputOverridesIt()
        {
            Step(In(moveX: -1f));
            for (int i = 0; i < 20; i++) Step(In());
            Assert.AreEqual(-1, _model.FacingDirection);

            Step(In(dodge: true));
            Assert.Less(_model.Velocity.x, 0f, "rolls left (facing)");

            _model.ResetState(grounded: true);
            Step(In(moveX: 1f, dodge: true));
            Assert.AreEqual(_config.RollSpeed, _model.Velocity.x, 1e-4f, "rolls right (input)");
            Assert.AreEqual(1, _model.FacingDirection);
        }

        [Test]
        public void Roll_InputDuringRoll_DoesNotSteer()
        {
            Step(In(moveX: 1f, dodge: true));

            Step(In(moveX: -1f));

            Assert.AreEqual(_config.RollSpeed, _model.Velocity.x, 1e-4f);
            Assert.AreEqual(1, _model.FacingDirection);
        }

        [Test]
        public void Dodge_Cooldown_035SecondsAfterRollEnds()
        {
            Step(In(dodge: true));
            for (int i = 1; i < ROLL_STEPS; i++) Step(In());
            Step(In()); // roll ends at the start of this step: cooldown starts
            for (int i = 1; i < COOLDOWN_STEPS - 1; i++) Step(In());

            Step(In(dodge: true)); // 0.333 s after the end
            Assert.AreEqual(MovementAction.None, _model.CurrentAction, "still cooling down");

            Step(In(dodge: true)); // 0.35 s after the end
            Assert.AreEqual(MovementAction.Roll, _model.CurrentAction);
        }

        [Test]
        public void Roll_JumpInLastThird_CancelsRollAndJumps()
        {
            int jumps = 0;
            _model.Jumped += _ => jumps++;
            Step(In(dodge: true));
            for (int i = 1; i < ROLL_CANCEL_OPEN_STEP - 1; i++) Step(In());

            Step(In(jump: true, held: true)); // 0.217 s into the 0.3 s roll

            Assert.AreEqual(1, jumps);
            Assert.AreEqual(MovementAction.None, _model.CurrentAction, "roll cancelled");
            Assert.Greater(_model.Velocity.y, 0f);
            Assert.LessOrEqual(Mathf.Abs(_model.Velocity.x), _config.MaxRunSpeed, "roll speed not kept");
            Assert.AreEqual(_config.DodgeCooldown, _model.DodgeCooldownRemaining, 1e-5f, "cooldown starts at the cancel");
        }

        [Test]
        public void Roll_JumpJustBeforeLastThird_BufferedUntilWindowOpens()
        {
            int jumps = 0;
            _model.Jumped += _ => jumps++;
            Step(In(dodge: true));
            for (int i = 1; i < ROLL_CANCEL_OPEN_STEP - 2; i++) Step(In());

            Step(In(jump: true, held: true)); // 0.2 s in: window not open yet
            Assert.AreEqual(0, jumps);
            Assert.AreEqual(MovementAction.Roll, _model.CurrentAction);

            Step(In(held: true)); // window opens, press still inside the 0.12 s buffer
            Assert.AreEqual(1, jumps);
            Assert.AreEqual(MovementAction.None, _model.CurrentAction);
        }

        [Test]
        public void Roll_JumpEarlyInRoll_BufferExpires_NoJump()
        {
            int jumps = 0;
            _model.Jumped += _ => jumps++;
            Step(In(dodge: true));

            Step(In(jump: true, held: true)); // 0.017 s in
            for (int i = 0; i < ROLL_STEPS + 2; i++) Step(In(held: true));

            Assert.AreEqual(0, jumps, "the press expired long before the cancel window");
        }

        [Test]
        public void Roll_CancelFractionZero_JumpNeverCancels()
        {
            _config = ScriptableObjectWithCancelFraction(0f);
            _model = new PlayerMovementModel(_config);
            _model.ResetState(grounded: true);
            int jumps = 0;
            _model.Jumped += _ => jumps++;
            Step(In(dodge: true));
            for (int i = 1; i < ROLL_STEPS - 1; i++) Step(In());

            Step(In(jump: true, held: true)); // last roll step
            Assert.AreEqual(0, jumps);

            Step(In(held: true));
            Assert.AreEqual(1, jumps, "buffered jump fires as the roll ends");
        }

        [Test]
        public void AirDash_JumpDuringDash_DoesNotCancel()
        {
            StartAirborneAt(5f);
            int jumps = 0;
            _model.Jumped += _ => jumps++;
            StepInAir(In(dodge: true));
            for (int i = 1; i < DASH_STEPS - 1; i++) StepInAir(In());

            StepInAir(In(jump: true, held: true)); // last dash step

            Assert.AreEqual(0, jumps, "GDD 2.2 gives the air-dash no cancel");
            Assert.AreEqual(MovementAction.AirDash, _model.CurrentAction);
        }

        private PlayerMovementConfig ScriptableObjectWithCancelFraction(float fraction)
        {
            Object.DestroyImmediate(_config);
            var config = ScriptableObject.CreateInstance<PlayerMovementConfig>();
            var so = new UnityEditor.SerializedObject(config);
            so.FindProperty("rollJumpCancelFraction").floatValue = fraction;
            so.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        // ---------- air-dash (GDD 2.2) ----------

        [Test]
        public void AirDash_InAir_Covers35UnitsIn015SecondsWithoutFalling()
        {
            StartAirborneAt(5f);
            MovementAction started = MovementAction.None;
            _model.DodgeStarted += k => started = k;

            Vector2 total = StepInAir(In(dodge: true));
            for (int i = 1; i < DASH_STEPS; i++) total += StepInAir(In());

            Assert.AreEqual(MovementAction.AirDash, started);
            Assert.AreEqual(_config.AirDashDistance, total.x, 1e-3f, "3.5 u");
            Assert.AreEqual(0f, total.y, 1e-5f, "horizontal, no gravity");

            StepInAir(In());
            Assert.AreEqual(MovementAction.None, _model.CurrentAction);
            Assert.LessOrEqual(_model.Velocity.x, _config.MaxRunSpeed, "exit speed capped to run speed");
        }

        [Test]
        public void AirDash_IFrames_First012Seconds()
        {
            StartAirborneAt(5f);
            StepInAir(In(dodge: true));
            for (int i = 1; i < DASH_IFRAME_STEPS; i++) StepInAir(In());
            Assert.IsTrue(_model.IsInvulnerable);

            StepInAir(In());
            Assert.IsFalse(_model.IsInvulnerable);
            Assert.IsFalse(_model.PassesThroughEnemies, "only the roll passes through enemies");
        }

        [Test]
        public void AirDash_SecondDodgeSameAirtime_DoesNothing()
        {
            StartAirborneAt(50f);
            StepInAir(In(dodge: true));
            for (int i = 0; i < DASH_STEPS + COOLDOWN_STEPS + 2; i++) StepInAir(In());
            Assert.AreEqual(0, _model.AirDashesRemaining);

            StepInAir(In(dodge: true));

            Assert.AreEqual(MovementAction.None, _model.CurrentAction);
        }

        [Test]
        public void AirDash_Landing_RefillsIt()
        {
            StartAirborneAt(2f);
            StepInAir(In(dodge: true));
            Assert.AreEqual(0, _model.AirDashesRemaining);

            for (int i = 0; i < MAX_STEPS && !_model.IsGrounded; i++) Step(In());

            Assert.IsTrue(_model.IsGrounded);
            Assert.AreEqual(_config.AirDashes, _model.AirDashesRemaining);
        }

        // ---------- hard landing (GDD 2.1) ----------

        [Test]
        public void HardLanding_FallOver8Units_Stuns025Seconds()
        {
            StartAirborneAt(10f);
            for (int i = 0; i < MAX_STEPS && !_model.IsGrounded; i++) Step(In());
            Assert.AreEqual(MovementAction.HardLanding, _model.CurrentAction);

            for (int i = 0; i < STUN_STEPS; i++) Step(In(moveX: 1f, jump: true));
            Assert.AreEqual(0f, _pos.x, 1e-5f, "no movement during the stagger");
            Assert.AreEqual(MovementAction.HardLanding, _model.CurrentAction);

            Step(In(moveX: 1f));
            Assert.AreEqual(MovementAction.None, _model.CurrentAction, "free after 0.25 s");
            Assert.Greater(_model.Velocity.x, 0f);
        }

        [Test]
        public void HardLanding_FallUnder8Units_NoStun()
        {
            StartAirborneAt(7.5f);
            float fallHeight = -1f;
            _model.Landed += h => fallHeight = h;

            for (int i = 0; i < MAX_STEPS && !_model.IsGrounded; i++) Step(In());

            Assert.AreEqual(MovementAction.None, _model.CurrentAction);
            Assert.That(fallHeight, Is.InRange(7f, 7.5f), "Landed reports the fall height");
        }

        [Test]
        public void HardLanding_DodgeJustAfterTouchdown_RollsInstead()
        {
            StartAirborneAt(10f);
            for (int i = 0; i < MAX_STEPS && !_model.IsGrounded; i++) Step(In());
            Step(In());

            Step(In(dodge: true)); // 0.033 s after touchdown

            Assert.AreEqual(MovementAction.Roll, _model.CurrentAction);
        }

        [Test]
        public void HardLanding_DodgeRejectedJustBeforeTouchdown_RollsOnLanding()
        {
            StartAirborneAt(10f);
            StepInAir(In(dodge: true)); // spends the air-dash
            for (int i = 0; i < MAX_STEPS && _pos.y > 0.5f; i++) StepInAir(In());
            int hardLandings = 0;
            _model.HardLanded += () => hardLandings++;

            Step(In(dodge: true)); // no air-dash left: press is kept
            for (int i = 0; i < MAX_STEPS && !_model.IsGrounded; i++) Step(In());

            Assert.AreEqual(MovementAction.Roll, _model.CurrentAction);
            Assert.AreEqual(0, hardLandings);
        }

        [Test]
        public void HardLanding_DodgeLateInStagger_StillStunned()
        {
            StartAirborneAt(10f);
            for (int i = 0; i < MAX_STEPS && !_model.IsGrounded; i++) Step(In());
            for (int i = 0; i < 7; i++) Step(In());

            Step(In(dodge: true)); // 0.133 s after touchdown, past the 0.1 s window

            Assert.AreEqual(MovementAction.HardLanding, _model.CurrentAction);
        }

        // ---------- drop-through (GDD 2.1) ----------

        // GDD 2.9: hold Down 0.3 s on a one-way platform to drop; Jump is not needed.
        // At 60 Hz the hold counts 1/60 s per step, so it completes on the 18th step.

        private void StandOnOneWay()
        {
            _floorIsOneWay = true;
            Step(In());
        }

        [Test]
        public void DropThrough_HoldDownForHoldTime_Drops()
        {
            StandOnOneWay();
            int drops = 0;
            _model.DroppedThrough += () => drops++;

            for (int i = 0; i < HOLD_STEPS - 1; i++) Step(In(down: true));
            _model.Tick(In(down: true), DT);

            Assert.AreEqual(1, drops);
            Assert.IsTrue(_model.IsDroppingThrough);
            Assert.IsFalse(_model.IsGrounded);
            Assert.LessOrEqual(_model.Velocity.y, 0f);
        }

        [Test]
        public void DropThrough_HoldDownOneStepShort_DoesNotDrop()
        {
            StandOnOneWay();
            int drops = 0;
            _model.DroppedThrough += () => drops++;

            for (int i = 0; i < HOLD_STEPS - 1; i++) Step(In(down: true)); // 0.283 s

            Assert.AreEqual(0, drops);
            Assert.IsTrue(_model.IsGrounded);
        }

        [Test]
        public void DropThrough_ReleasingDown_RestartsTheHold()
        {
            StandOnOneWay();
            int drops = 0;
            _model.DroppedThrough += () => drops++;

            for (int i = 0; i < HOLD_STEPS - 1; i++) Step(In(down: true));
            Step(In());                                                   // tap released
            for (int i = 0; i < HOLD_STEPS - 1; i++) Step(In(down: true)); // new hold, one step short

            Assert.AreEqual(0, drops);
        }

        [Test]
        public void DropThrough_HoldDownOnSolidGround_DoesNotDrop()
        {
            Step(In());
            int drops = 0;
            _model.DroppedThrough += () => drops++;

            for (int i = 0; i < HOLD_STEPS * 2; i++) Step(In(down: true));

            Assert.AreEqual(0, drops);
            Assert.IsTrue(_model.IsGrounded);
        }

        [Test]
        public void DropThrough_DownJumpOnOneWay_JumpsInstead()
        {
            StandOnOneWay();
            int jumps = 0, drops = 0;
            _model.Jumped += _ => jumps++;
            _model.DroppedThrough += () => drops++;

            Step(In(jump: true, held: true, down: true));

            Assert.AreEqual(1, jumps, "Down + Jump is an ordinary jump now (GDD 2.9)");
            Assert.AreEqual(0, drops);
        }

        [Test]
        public void DropThrough_DefaultHoldTime_IsPointThreeSeconds()
        {
            Assert.AreEqual(HOLD_STEPS * DT, _config.DropThroughHoldTime, 1e-4f);
        }

        [Test]
        public void DropThrough_Window_EndsAfterDropThroughTime()
        {
            StandOnOneWay();
            for (int i = 0; i < HOLD_STEPS - 1; i++) Step(In(down: true));
            StepInAir(In(down: true)); // drops on this step
            for (int i = 1; i < DROP_STEPS - 1; i++) StepInAir(In());
            Assert.IsTrue(_model.IsDroppingThrough, "0.033 s left");
            for (int i = 0; i < 3; i++) StepInAir(In()); // one spare step for float rounding

            Assert.IsFalse(_model.IsDroppingThrough);
        }

        // ---------- ledge grab and climb (GDD 2.1) ----------

        [Test]
        public void CanGrabLedge_FallingAgainstWall_True()
        {
            StartAirborneAt(5f);
            StepInAir(In(moveX: 1f));

            bool can = _model.CanGrabLedge(new MoveResult { HitWallRight = true }, out int dir);

            Assert.IsTrue(can);
            Assert.AreEqual(1, dir);
        }

        [Test]
        public void CanGrabLedge_RisingOrGroundedOrNoWall_False()
        {
            StartAirborneAt(0f);
            _model.ResetState(grounded: true);
            Step(In(jump: true, held: true)); // rising
            Assert.IsFalse(_model.CanGrabLedge(new MoveResult { HitWallRight = true }, out _), "rising");

            _model.ResetState(grounded: true);
            Assert.IsFalse(_model.CanGrabLedge(new MoveResult { HitWallLeft = true, Grounded = true }, out _), "grounded");

            StartAirborneAt(5f);
            StepInAir(In());
            Assert.IsFalse(_model.CanGrabLedge(new MoveResult(), out _), "no wall");
        }

        [Test]
        public void LedgeClimb_Reaches_Target_In02Seconds_ThenFree()
        {
            StartAirborneAt(5f);
            StepInAir(In());
            var from = new Vector2(0f, 5f);
            var to = new Vector2(0.63f, 6.9f);
            _model.BeginLedgeClimb(from, to);
            Vector2 pos = from;

            for (int i = 0; i < CLIMB_STEPS - 1; i++)
            {
                pos += _model.Tick(In(moveX: -1f, jump: true), DT); // input ignored
                _model.ApplyCollisions(new MoveResult { Position = pos });
            }
            Assert.AreEqual(MovementAction.LedgeClimb, _model.CurrentAction);

            pos += _model.Tick(In(), DT);
            _model.ApplyCollisions(new MoveResult { Position = pos, Grounded = true });

            Assert.AreEqual(to.x, pos.x, 1e-4f);
            Assert.AreEqual(to.y, pos.y, 1e-4f);
            Assert.AreEqual(MovementAction.None, _model.CurrentAction);
            Assert.IsTrue(_model.IsGrounded);
            Assert.AreEqual(1, _model.FacingDirection);
        }

        [Test]
        public void LedgeClimbPath_RisesFirstThenMovesOver()
        {
            var from = new Vector2(0f, 0f);
            var to = new Vector2(1f, 2f);

            Vector2 mid = PlayerMovementModel.LedgeClimbPath(from, to, 0.5f, 0.5f);
            Vector2 quarter = PlayerMovementModel.LedgeClimbPath(from, to, 0.25f, 0.5f);

            Assert.AreEqual(new Vector2(0f, 2f), mid);
            Assert.AreEqual(new Vector2(0f, 1f), quarter);
            Assert.AreEqual(to, PlayerMovementModel.LedgeClimbPath(from, to, 1f, 0.5f));
        }

        [Test]
        public void LedgeClimb_DuringAirDash_EndsDashAndStartsCooldown()
        {
            StartAirborneAt(5f);
            StepInAir(In(dodge: true));

            _model.BeginLedgeClimb(_pos, _pos + new Vector2(0.6f, 1f));

            Assert.AreEqual(MovementAction.LedgeClimb, _model.CurrentAction);
            Assert.AreEqual(_config.DodgeCooldown, _model.DodgeCooldownRemaining, 1e-5f);
            Assert.IsFalse(_model.IsInvulnerable);
        }
    }
}
