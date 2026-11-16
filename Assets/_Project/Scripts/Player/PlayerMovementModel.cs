using System;
using UnityEngine;

namespace Sightless.Player
{
    /// <summary>
    /// Input for one fixed step of the movement model.
    /// </summary>
    public struct MovementInput
    {
        /// <summary>Horizontal axis, -1 (left) to 1 (right).</summary>
        public float MoveX;

        /// <summary>True if jump was pressed since the previous fixed step.</summary>
        public bool JumpPressed;

        /// <summary>True while the jump button is held.</summary>
        public bool JumpHeld;

        /// <summary>True if Dodge was pressed since the previous fixed step (GDD 2.2).</summary>
        public bool DodgePressed;

        /// <summary>True while Down is held. Held for DropThroughHoldTime on a one-way platform, it drops through (GDD 2.1, 2.9).</summary>
        public bool DownHeld;
    }

    /// <summary>
    /// Exclusive action the Disciple is locked into. <see cref="None"/> is free movement.
    /// Transitions (all others are impossible):
    /// None → Roll (Dodge on ground), None → AirDash (Dodge in air, one per airtime),
    /// Roll → None (Jump in the roll's last RollJumpCancelFraction; the air-dash cannot be cancelled),
    /// None/AirDash → LedgeClimb (auto grab), None → HardLanding (fall &gt; 8 u),
    /// HardLanding → Roll (Dodge within the landing window), and every action → None when it ends.
    /// </summary>
    public enum MovementAction
    {
        /// <summary>Free run and jump.</summary>
        None,
        /// <summary>Ground roll: fixed speed, i-frames at the start, passes through enemies (GDD 2.2).</summary>
        Roll,
        /// <summary>Horizontal air-dash, no gravity, i-frames at the start (GDD 2.2).</summary>
        AirDash,
        /// <summary>Automatic climb onto a grabbed ledge (GDD 2.1).</summary>
        LedgeClimb,
        /// <summary>Stagger after a fall higher than the hard-landing height (GDD 2.1).</summary>
        HardLanding,
    }

    /// <summary>
    /// Pure movement rules of the Disciple, with no Unity physics: run with ground and
    /// air acceleration, jump, double jump, variable jump, faster fall with apex hang,
    /// coyote time and jump buffer (GDD 2.1, 2.8), plus roll, air-dash, ledge climb,
    /// drop-through and hard landing (GDD 2.1, 2.2). Collision is done by
    /// <see cref="KinematicMover2D"/>; the caller feeds its result back through
    /// <see cref="ApplyCollisions"/>. One call to <see cref="Tick"/> per fixed step.
    /// </summary>
    public sealed class PlayerMovementModel
    {
        private const float INPUT_DEADZONE = 0.01f;
        private const float TIME_EPSILON = 1e-4f;

        private readonly PlayerMovementConfig _config;

        private float _timeSinceGrounded = float.PositiveInfinity;
        private float _timeSinceJumpPressed = float.PositiveInfinity;
        private float _timeSinceDodgePressed = float.PositiveInfinity;
        private bool _canCutJump;
        private bool _groundIsOneWay;
        private float _dropThroughLeft;
        private float _downHeldOnOneWay;
        private float _dodgeCooldownLeft;
        private float _actionElapsed;
        private int _actionDirection = 1;
        private float _moveX;
        private float _airPeakY = float.NaN;
        private Vector2 _climbFrom;
        private Vector2 _climbTo;
        private Vector2 _climbPosition;

        /// <summary>Raised when a jump starts. The argument is true for an air (double) jump.</summary>
        public event Action<bool> Jumped;

        /// <summary>Raised on the step the Disciple touches ground after being airborne. The argument is the fall height (peak to landing), u.</summary>
        public event Action<float> Landed;

        /// <summary>Raised when a Dodge starts; the argument is <see cref="MovementAction.Roll"/> or <see cref="MovementAction.AirDash"/>.</summary>
        public event Action<MovementAction> DodgeStarted;

        /// <summary>Raised when a ledge is grabbed and the climb starts. The argument is the ledge side, 1 right or -1 left.</summary>
        public event Action<int> LedgeClimbStarted;

        /// <summary>Raised when holding Down drops through a one-way platform.</summary>
        public event Action DroppedThrough;

        /// <summary>Raised when a fall higher than the hard-landing height ends in a stagger.</summary>
        public event Action HardLanded;

        /// <summary>Current velocity, u/s.</summary>
        public Vector2 Velocity { get; private set; }

        /// <summary>True while standing on ground (from the last collision result).</summary>
        public bool IsGrounded { get; private set; }

        /// <summary>1 when facing right, -1 when facing left. Follows the last horizontal input or the dodge direction.</summary>
        public int FacingDirection { get; private set; } = 1;

        /// <summary>Air jumps left before the next landing.</summary>
        public int AirJumpsRemaining { get; private set; }

        /// <summary>Air-dashes left before the next landing.</summary>
        public int AirDashesRemaining { get; private set; }

        /// <summary>The action the Disciple is locked into, or <see cref="MovementAction.None"/>.</summary>
        public MovementAction CurrentAction { get; private set; }

        /// <summary>True during a roll or an air-dash.</summary>
        public bool IsDodging => CurrentAction == MovementAction.Roll || CurrentAction == MovementAction.AirDash;

        /// <summary>True while climbing onto a ledge; collisions are not applied during the climb.</summary>
        public bool IsClimbingLedge => CurrentAction == MovementAction.LedgeClimb;

        /// <summary>
        /// True during the i-frames of a roll (first 0.2 s) or an air-dash (first 0.12 s), GDD 2.2.
        /// Combat (DEV-05+) reads this to ignore hits.
        /// </summary>
        public bool IsInvulnerable =>
            (CurrentAction == MovementAction.Roll && _actionElapsed <= _config.RollInvulnerableTime + TIME_EPSILON)
            || (CurrentAction == MovementAction.AirDash && _actionElapsed <= _config.AirDashInvulnerableTime + TIME_EPSILON);

        /// <summary>True for the whole roll: enemy bodies do not block the Disciple (GDD 2.2).</summary>
        public bool PassesThroughEnemies => CurrentAction == MovementAction.Roll;

        /// <summary>True for a short time after a drop-through: one-way platforms do not hold the Disciple.</summary>
        public bool IsDroppingThrough => _dropThroughLeft > 0f;

        /// <summary>Time left before the next Dodge may start, s.</summary>
        public float DodgeCooldownRemaining => _dodgeCooldownLeft;

        /// <summary>
        /// Set by a HazardAssistZone while the Disciple is near a pit or spikes; switches
        /// coyote time to <see cref="PlayerMovementConfig.CoyoteTimeNearHazard"/>.
        /// </summary>
        public bool NearHazard { get; set; }

        /// <summary>Creates a model that reads every value from <paramref name="config"/>.</summary>
        public PlayerMovementModel(PlayerMovementConfig config)
        {
            _config = config != null ? config : throw new ArgumentNullException(nameof(config));
            AirJumpsRemaining = config.AirJumps;
            AirDashesRemaining = config.AirDashes;
        }

        /// <summary>
        /// Clears velocity, timers and any action, e.g. after a respawn or teleport.
        /// </summary>
        /// <param name="grounded">Whether the new position is on ground.</param>
        public void ResetState(bool grounded)
        {
            Velocity = Vector2.zero;
            IsGrounded = grounded;
            _timeSinceGrounded = grounded ? 0f : float.PositiveInfinity;
            _timeSinceJumpPressed = float.PositiveInfinity;
            _timeSinceDodgePressed = float.PositiveInfinity;
            _canCutJump = false;
            _groundIsOneWay = false;
            _dropThroughLeft = 0f;
            _downHeldOnOneWay = 0f;
            _dodgeCooldownLeft = 0f;
            _actionElapsed = 0f;
            _airPeakY = float.NaN;
            CurrentAction = MovementAction.None;
            AirJumpsRemaining = _config.AirJumps;
            AirDashesRemaining = _config.AirDashes;
        }

        /// <summary>
        /// Advances the rules by one step and returns the displacement to attempt this step.
        /// The displacement uses the average of start and end velocity, so jump heights
        /// match the config exactly at any step length. During a ledge climb the
        /// displacement follows the climb path and must be applied without collision.
        /// </summary>
        /// <param name="input">Input sampled for this step.</param>
        /// <param name="deltaTime">Step length, s (the fixed timestep).</param>
        /// <returns>Displacement in units, to pass to the mover.</returns>
        public Vector2 Tick(in MovementInput input, float deltaTime)
        {
            _timeSinceGrounded = IsGrounded ? 0f : _timeSinceGrounded + deltaTime;
            _timeSinceJumpPressed = input.JumpPressed ? 0f : _timeSinceJumpPressed + deltaTime;
            _timeSinceDodgePressed = input.DodgePressed ? 0f : _timeSinceDodgePressed + deltaTime;
            _dropThroughLeft = Mathf.Max(0f, _dropThroughLeft - deltaTime);
            _moveX = Mathf.Clamp(input.MoveX, -1f, 1f);

            if (CurrentAction == MovementAction.LedgeClimb)
                return TickLedgeClimb(deltaTime);

            // The cooldown runs from the end of a dodge, not its start.
            if (!IsDodging)
                _dodgeCooldownLeft = Mathf.Max(0f, _dodgeCooldownLeft - deltaTime);

            Vector2 v = Velocity;
            FinishExpiredAction(ref v);

            if (input.DodgePressed && CanStartDodgeNow())
                TryStartDodge();

            // Jump may cancel a ground roll in its last RollJumpCancelFraction; an earlier press
            // stays in the jump buffer and fires once the window opens (if still buffered).
            bool rollCancelOpen = CurrentAction == MovementAction.Roll
                && _actionElapsed >= _config.RollDuration * (1f - _config.RollJumpCancelFraction) - TIME_EPSILON;

            // Holding Down on a one-way platform drops through it once held long enough (GDD 2.9).
            // Jump is not needed, and Down + Jump is an ordinary jump.
            bool holdingDownOnOneWay = input.DownHeld && IsGrounded && _groundIsOneWay
                && CurrentAction == MovementAction.None;
            _downHeldOnOneWay = holdingDownOnOneWay ? _downHeldOnOneWay + deltaTime : 0f;
            if (holdingDownOnOneWay && _downHeldOnOneWay >= _config.DropThroughHoldTime - TIME_EPSILON)
            {
                _downHeldOnOneWay = 0f;
                StartDropThrough(ref v);
            }

            if (CurrentAction == MovementAction.None || rollCancelOpen)
            {
                if (TryJump(input, ref v) && rollCancelOpen)
                    EndDodge(ref v);

                if (_canCutJump && !input.JumpHeld && v.y > 0f)
                {
                    v.y *= _config.JumpCutMultiplier;
                    _canCutJump = false;
                }
            }

            Vector2 start;
            switch (CurrentAction)
            {
                case MovementAction.Roll:
                    v.x = _actionDirection * _config.RollSpeed;
                    start = v;
                    v.y = StepVertical(v.y, deltaTime); // rolling off a ledge falls
                    break;

                case MovementAction.AirDash:
                    v = new Vector2(_actionDirection * _config.AirDashSpeed, 0f);
                    start = v;
                    break;

                case MovementAction.HardLanding:
                    v.x = 0f;
                    start = v;
                    v.y = StepVertical(v.y, deltaTime);
                    break;

                default:
                    start = v;
                    v.x = StepHorizontal(v.x, _moveX, deltaTime);
                    v.y = StepVertical(v.y, deltaTime);
                    break;
            }

            if (v.y <= 0f) _canCutJump = false;
            if (CurrentAction != MovementAction.None) _actionElapsed += deltaTime;

            Velocity = v;
            return (start + v) * (0.5f * deltaTime);
        }

        /// <summary>
        /// Applies what the mover hit this step: stops velocity into walls and ceilings,
        /// updates ground state, refills air jumps and air-dashes on landing, and starts the
        /// hard-landing stagger after a long fall. Ignored during a ledge climb.
        /// </summary>
        /// <param name="result">Result of <see cref="KinematicMover2D.Move"/> for this step.</param>
        public void ApplyCollisions(in MoveResult result)
        {
            if (CurrentAction == MovementAction.LedgeClimb)
                return;

            Vector2 v = Velocity;

            if (result.HitCeiling && v.y > 0f)
            {
                v.y = 0f;
                _canCutJump = false;
            }

            if ((result.HitWallRight && v.x > 0f) || (result.HitWallLeft && v.x < 0f))
                v.x = 0f;

            bool wasGrounded = IsGrounded;
            IsGrounded = result.Grounded;
            _groundIsOneWay = result.Grounded && result.GroundIsOneWay;

            float y = result.Position.y;
            float fallHeight = 0f;
            if (IsGrounded)
            {
                if (v.y < 0f) v.y = 0f;
                AirJumpsRemaining = _config.AirJumps;
                AirDashesRemaining = _config.AirDashes;
                if (!wasGrounded && !float.IsNaN(_airPeakY))
                    fallHeight = Mathf.Max(0f, _airPeakY - y);
                _airPeakY = y;
            }
            else
            {
                _airPeakY = float.IsNaN(_airPeakY) ? y : Mathf.Max(_airPeakY, y);
            }

            Velocity = v;

            if (IsGrounded && !wasGrounded)
            {
                Landed?.Invoke(fallHeight);
                if (fallHeight > _config.HardLandingHeight && CurrentAction == MovementAction.None)
                    BeginHardLanding();
            }
        }

        /// <summary>
        /// Whether this step's collision result allows an automatic ledge grab (GDD 2.1):
        /// airborne, not rising, free or air-dashing, and pressed against a wall.
        /// The caller then asks <see cref="KinematicMover2D.TryFindLedge"/> for a ledge
        /// within reach and calls <see cref="BeginLedgeClimb"/>.
        /// </summary>
        /// <param name="result">Result of the move this step, after <see cref="ApplyCollisions"/>.</param>
        /// <param name="direction">Side of the wall: 1 right, -1 left, 0 none.</param>
        public bool CanGrabLedge(in MoveResult result, out int direction)
        {
            direction = result.HitWallRight ? 1 : result.HitWallLeft ? -1 : 0;
            if (direction == 0 || IsGrounded)
                return false;
            if (CurrentAction != MovementAction.None && CurrentAction != MovementAction.AirDash)
                return false;
            return Velocity.y <= 0f;
        }

        /// <summary>
        /// Starts the climb from <paramref name="from"/> to <paramref name="to"/> (collider centres),
        /// taking <see cref="PlayerMovementConfig.LedgeClimbTime"/>. Ends an air-dash in progress.
        /// </summary>
        public void BeginLedgeClimb(Vector2 from, Vector2 to)
        {
            if (IsDodging) _dodgeCooldownLeft = _config.DodgeCooldown;

            int dir = to.x >= from.x ? 1 : -1;
            CurrentAction = MovementAction.LedgeClimb;
            _actionElapsed = 0f;
            _actionDirection = dir;
            FacingDirection = dir;
            _climbFrom = from;
            _climbTo = to;
            _climbPosition = from;
            _canCutJump = false;
            _airPeakY = float.NaN; // climbing up is not a fall
            Velocity = Vector2.zero;
            LedgeClimbStarted?.Invoke(dir);
        }

        /// <summary>
        /// Position on the climb path at progress <paramref name="t"/> (0-1): rise straight up
        /// for the first <paramref name="riseFraction"/> of the climb, then move over the ledge.
        /// </summary>
        public static Vector2 LedgeClimbPath(Vector2 from, Vector2 to, float t, float riseFraction)
        {
            riseFraction = Mathf.Clamp(riseFraction, 0.01f, 0.99f);
            float rise = Mathf.Clamp01(t / riseFraction);
            float over = Mathf.Clamp01((t - riseFraction) / (1f - riseFraction));
            return new Vector2(Mathf.Lerp(from.x, to.x, over), Mathf.Lerp(from.y, to.y, rise));
        }

        private Vector2 TickLedgeClimb(float deltaTime)
        {
            _actionElapsed += deltaTime;
            bool done = _actionElapsed >= _config.LedgeClimbTime - TIME_EPSILON;
            float t = done ? 1f : _actionElapsed / _config.LedgeClimbTime;

            Vector2 next = LedgeClimbPath(_climbFrom, _climbTo, t, _config.LedgeClimbRiseFraction);
            Vector2 delta = next - _climbPosition;
            _climbPosition = next;
            Velocity = Vector2.zero;

            if (done)
            {
                // The next ApplyCollisions finds the ledge top and lands (Landed with 0 fall height).
                CurrentAction = MovementAction.None;
                _actionElapsed = 0f;
            }

            return delta;
        }

        private void FinishExpiredAction(ref Vector2 v)
        {
            bool expired =
                (CurrentAction == MovementAction.Roll && _actionElapsed >= _config.RollDuration - TIME_EPSILON)
                || (CurrentAction == MovementAction.AirDash && _actionElapsed >= _config.AirDashDuration - TIME_EPSILON);

            if (expired)
            {
                EndDodge(ref v);
            }
            else if (CurrentAction == MovementAction.HardLanding
                     && _actionElapsed >= _config.HardLandingStunTime - TIME_EPSILON)
            {
                CurrentAction = MovementAction.None;
                _actionElapsed = 0f;
            }
        }

        /// <summary>Ends a roll or air-dash (expired or cancelled by a jump) and starts the cooldown.</summary>
        private void EndDodge(ref Vector2 v)
        {
            // Keep running speed so a held direction carries on smoothly.
            v.x = Mathf.Clamp(v.x, -_config.MaxRunSpeed, _config.MaxRunSpeed);
            _dodgeCooldownLeft = _config.DodgeCooldown;
            CurrentAction = MovementAction.None;
            _actionElapsed = 0f;
        }

        private bool CanStartDodgeNow()
        {
            if (_dodgeCooldownLeft > TIME_EPSILON)
                return false;
            if (CurrentAction == MovementAction.None)
                return true;
            // "No stagger if you Dodge right as you land" (GDD 2.1).
            return CurrentAction == MovementAction.HardLanding
                && IsGrounded
                && _actionElapsed <= _config.HardLandingDodgeWindow + TIME_EPSILON;
        }

        /// <summary>Roll on the ground, air-dash in the air if one is left. Direction: held input, else facing.</summary>
        private bool TryStartDodge()
        {
            int dir = Mathf.Abs(_moveX) > INPUT_DEADZONE ? (_moveX > 0f ? 1 : -1) : FacingDirection;

            MovementAction kind;
            if (IsGrounded)
            {
                kind = MovementAction.Roll;
            }
            else if (AirDashesRemaining > 0)
            {
                kind = MovementAction.AirDash;
                AirDashesRemaining--;
            }
            else
            {
                return false; // kept in _timeSinceDodgePressed for a hard landing
            }

            CurrentAction = kind;
            _actionElapsed = 0f;
            _actionDirection = dir;
            FacingDirection = dir;
            _canCutJump = false;
            _timeSinceDodgePressed = float.PositiveInfinity; // press consumed
            DodgeStarted?.Invoke(kind);
            return true;
        }

        private void BeginHardLanding()
        {
            bool dodgedAtTouchdown = _timeSinceDodgePressed <= _config.HardLandingDodgeWindow + TIME_EPSILON
                && _dodgeCooldownLeft <= TIME_EPSILON;
            if (dodgedAtTouchdown && TryStartDodge())
                return;

            CurrentAction = MovementAction.HardLanding;
            _actionElapsed = 0f;
            Velocity = new Vector2(0f, Velocity.y);
            HardLanded?.Invoke();
        }

        /// <summary>Jumps or double-jumps if the input allows; true if one of them started.</summary>
        private bool TryJump(in MovementInput input, ref Vector2 v)
        {
            if (_timeSinceJumpPressed > _config.JumpBufferTime)
                return false;

            float coyote = NearHazard ? _config.CoyoteTimeNearHazard : _config.CoyoteTime;
            bool canGroundJump = IsGrounded || _timeSinceGrounded <= coyote;

            if (canGroundJump)
            {
                v.y = _config.JumpVelocity;
                StartJump(isAirJump: false);
                return true;
            }

            if (input.JumpPressed && AirJumpsRemaining > 0)
            {
                // Air jumps only fire on a fresh press; a buffered press is kept for landing.
                v.y = _config.DoubleJumpVelocity;
                AirJumpsRemaining--;
                StartJump(isAirJump: true);
                return true;
            }

            return false;
        }

        private void StartDropThrough(ref Vector2 v)
        {
            _dropThroughLeft = _config.DropThroughTime;
            IsGrounded = false;
            _groundIsOneWay = false;
            _timeSinceGrounded = float.PositiveInfinity; // no coyote jump back up
            _timeSinceJumpPressed = float.PositiveInfinity; // the press is spent on the drop
            if (v.y > 0f) v.y = 0f;
            DroppedThrough?.Invoke();
        }

        private void StartJump(bool isAirJump)
        {
            IsGrounded = false;
            _timeSinceGrounded = float.PositiveInfinity; // coyote is spent
            _timeSinceJumpPressed = float.PositiveInfinity; // buffer is spent
            _canCutJump = true;
            Jumped?.Invoke(isAirJump);
        }

        private float StepHorizontal(float vx, float moveX, float deltaTime)
        {
            bool hasInput = Mathf.Abs(moveX) > INPUT_DEADZONE;
            if (hasInput) FacingDirection = moveX > 0f ? 1 : -1;

            float target = hasInput ? moveX * _config.MaxRunSpeed : 0f;

            // Accelerate only when speeding up in the current direction; slowing down,
            // stopping and turning around all use the (stronger on ground) deceleration.
            bool speedingUp = hasInput
                && (vx == 0f || Mathf.Sign(vx) == Mathf.Sign(target))
                && Mathf.Abs(target) > Mathf.Abs(vx);

            float rate = IsGrounded
                ? (speedingUp ? _config.GroundAcceleration : _config.GroundDeceleration)
                : (speedingUp ? _config.AirAcceleration : _config.AirDeceleration);

            return Mathf.MoveTowards(vx, target, rate * deltaTime);
        }

        /// <summary>
        /// Gravity per GDD 2.1, "Rơi" row: fall gravity × 1.8, terminal 20 u/s, apex hang × 0.5
        /// while |vy| &lt; 2 u/s. The hang does not depend on the jump button being held.
        /// </summary>
        private float StepVertical(float vy, float deltaTime)
        {
            if (IsGrounded)
                return Mathf.Max(vy, 0f);

            float gravity = _config.Gravity;
            if (Mathf.Abs(vy) < _config.ApexHangSpeedThreshold)
                gravity *= _config.ApexHangGravityMultiplier;
            else if (vy < 0f)
                gravity *= _config.FallGravityMultiplier;

            return Mathf.Max(vy - gravity * deltaTime, -_config.MaxFallSpeed);
        }
    }
}
