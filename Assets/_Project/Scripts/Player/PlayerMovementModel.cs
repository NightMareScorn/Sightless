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
    /// None → HardLanding (fall &gt; 8 u),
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
        /// <summary>Stagger after a fall higher than the hard-landing height (GDD 2.1).</summary>
        HardLanding,
    }

    /// <summary>
    /// Pure movement rules of the Disciple, with no Unity physics: run with ground and
    /// air acceleration, jump, double jump, variable jump, faster fall with apex hang,
    /// coyote time and jump buffer (GDD 2.1, 2.8), plus roll, air-dash,
    /// drop-through and hard landing (GDD 2.1, 2.2). Collision is done by
    /// <see cref="KinematicMover2D"/>; the caller feeds its result back through
    /// <see cref="ApplyCollisions"/>. One call to <see cref="Tick"/> per fixed step.
    /// </summary>
    public sealed class PlayerMovementModel
    {
        private const float INPUT_DEADZONE = 0.01f;
        private const float TIME_EPSILON = 1e-4f;
        /// <summary>A roll override still applies to a roll this old (about two 60 Hz fixed steps).</summary>
        private const float OVERRIDE_LATE_WINDOW = 0.04f;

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
        private float _rollSpeed;
        private int _overrideDirection;
        private float _overrideDistance;
        private float _moveX;
        private float _airPeakY = float.NaN;

        /// <summary>Raised when a jump starts. The argument is true for an air (double) jump.</summary>
        public event Action<bool> Jumped;

        /// <summary>Raised on the step the Disciple touches ground after being airborne. The argument is the fall height (peak to landing), u.</summary>
        public event Action<float> Landed;

        /// <summary>Raised when a Dodge starts; the argument is <see cref="MovementAction.Roll"/> or <see cref="MovementAction.AirDash"/>.</summary>
        public event Action<MovementAction> DodgeStarted;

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
        /// True when a Dodge pressed now would start a roll or an air-dash: the cooldown is over, no roll or
        /// air-dash is running (a hard landing only within its Dodge window) and, in the air, an air-dash is left.
        /// Combat counts a Dodge press only when this is true (GDD 2.2, DEV-07 S2): a press that makes no roll is
        /// not an answer, so mashing Dodge cannot score.
        /// </summary>
        public bool CanStartDodge => CanStartDodgeNow() && (IsGrounded || AirDashesRemaining > 0);

        /// <summary>
        /// Set by a HazardAssistZone while the Disciple is near a pit or spikes; switches
        /// coyote time to <see cref="PlayerMovementConfig.CoyoteTimeNearHazard"/>.
        /// </summary>
        public bool NearHazard { get; set; }

        /// <summary>
        /// Distance of a roll that must carry the Disciple through an enemy and out behind it (DEV-07, user
        /// decision Q5-A): max(roll distance, |dx| + both half widths + margin).
        /// </summary>
        /// <param name="dx">Enemy centre x − Disciple centre x (u).</param>
        /// <param name="playerHalfWidth">Half the Disciple's body width (u).</param>
        /// <param name="enemyHalfWidth">Half the enemy's body width (u).</param>
        /// <param name="margin">Clearance left behind the enemy (u).</param>
        /// <param name="rollDistance">The normal roll distance (u).</param>
        public static float DodgeThroughDistance(float dx, float playerHalfWidth, float enemyHalfWidth, float margin,
            float rollDistance) =>
            Mathf.Max(rollDistance, Mathf.Abs(dx) + playerHalfWidth + enemyHalfWidth + margin);

        /// <summary>
        /// Body centre x <paramref name="seconds"/> after a dodge starts at <paramref name="startX"/> in direction
        /// <paramref name="direction"/>: <paramref name="distance"/> covered at constant speed in
        /// <paramref name="duration"/>, then still (DEV-07 T7: roll 4 u / 0.3 s, air-dash 3.5 u / 0.15 s).
        /// </summary>
        public static float PredictDodgeX(float startX, int direction, float distance, float duration, float seconds)
        {
            float progress = duration > 0f ? Mathf.Clamp01(seconds / duration) : 1f;
            return startX + (direction < 0 ? -1f : 1f) * distance * progress;
        }

        /// <summary>
        /// GDD 5.6 (DEV-07 S3, replaces Q5-A): a Perfect Dodge against the Spear pulls the roll through and behind
        /// the Spearman only when the roll already points at it AND it stands within <paramref name="maxPullDistance"/>
        /// (centre to centre). Rolling away, or from farther, keeps the normal roll.
        /// </summary>
        /// <param name="rollDirection">1 right, -1 left: the held direction, else the facing (or the running roll's).</param>
        /// <param name="dx">Enemy centre x − Disciple centre x (u).</param>
        /// <param name="maxPullDistance">Largest |dx| that still pulls (u). GDD 5.6: 4.</param>
        public static bool ShouldDodgeThrough(int rollDirection, float dx, float maxPullDistance)
        {
            if (Mathf.Abs(dx) > maxPullDistance + TIME_EPSILON) return false;
            int toward = dx < 0f ? -1 : 1;
            return rollDirection == toward;
        }

        /// <summary>
        /// Direction of the Dodge a press makes now: the running roll's direction if one started in the last couple
        /// of steps, else the held horizontal input, else the facing (same rule as <see cref="TryStartDodge"/>).
        /// </summary>
        /// <param name="heldMoveX">Horizontal input held right now (-1..1).</param>
        public int DodgeDirectionFor(float heldMoveX)
        {
            if (CurrentAction == MovementAction.Roll && _actionElapsed <= OVERRIDE_LATE_WINDOW + TIME_EPSILON)
                return _actionDirection;
            return Mathf.Abs(heldMoveX) > INPUT_DEADZONE ? (heldMoveX > 0f ? 1 : -1) : FacingDirection;
        }

        /// <summary>
        /// Makes the next ground roll go in <paramref name="direction"/> over at least
        /// <paramref name="minDistance"/> in the usual roll duration (Perfect Dodge against the Spear: through and
        /// behind it). Applies to a roll started in this step or the previous one (the request can arrive
        /// right after the Dodge press was consumed), otherwise to a roll that starts in the next step;
        /// it is dropped after that step either way. Air-dashes are never changed.
        /// </summary>
        public void RequestRollOverride(int direction, float minDistance)
        {
            _overrideDirection = direction < 0 ? -1 : 1;
            _overrideDistance = minDistance;
            if (CurrentAction == MovementAction.Roll && _actionElapsed <= OVERRIDE_LATE_WINDOW + TIME_EPSILON)
                ApplyRollOverride();
        }

        /// <summary>Speed of the current roll, u/s (the config's roll speed unless overridden).</summary>
        public float CurrentRollSpeed => _rollSpeed > 0f ? _rollSpeed : _config.RollSpeed;

        /// <summary>Creates a model that reads every value from <paramref name="config"/>.</summary>
        public PlayerMovementModel(PlayerMovementConfig config)
        {
            _config = config != null ? config : throw new ArgumentNullException(nameof(config));
            AirJumpsRemaining = config.AirJumps;
            AirDashesRemaining = config.AirDashes;
        }

        /// <summary>Turns to face <paramref name="direction"/> (sign; 0 keeps the facing). For scripted scenes (LD-01).</summary>
        public void Face(int direction)
        {
            if (direction != 0) FacingDirection = direction < 0 ? -1 : 1;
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
            _overrideDirection = 0;
            _airPeakY = float.NaN;
            CurrentAction = MovementAction.None;
            AirJumpsRemaining = _config.AirJumps;
            AirDashesRemaining = _config.AirDashes;
        }

        /// <summary>
        /// Advances the rules by one step and returns the displacement to attempt this step.
        /// The displacement uses the average of start and end velocity, so jump heights
        /// match the config exactly at any step length.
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

            // The cooldown runs from the end of a dodge, not its start.
            if (!IsDodging)
                _dodgeCooldownLeft = Mathf.Max(0f, _dodgeCooldownLeft - deltaTime);

            Vector2 v = Velocity;
            FinishExpiredAction(ref v);

            if (input.DodgePressed && CanStartDodgeNow())
                TryStartDodge();
            _overrideDirection = 0; // a roll override lives for one step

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
                    v.x = _actionDirection * CurrentRollSpeed;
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
        /// hard-landing stagger after a long fall.
        /// </summary>
        /// <param name="result">Result of <see cref="KinematicMover2D.Move"/> for this step.</param>
        public void ApplyCollisions(in MoveResult result)
        {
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
            _rollSpeed = _config.RollSpeed;
            if (kind == MovementAction.Roll && _overrideDirection != 0) ApplyRollOverride();
            _canCutJump = false;
            _timeSinceDodgePressed = float.PositiveInfinity; // press consumed
            DodgeStarted?.Invoke(kind);
            return true;
        }

        private void ApplyRollOverride()
        {
            // Keep the roll's duration: the distance (measured from where the Disciple is now) is covered in the
            // time the roll has left.
            float remaining = _config.RollDuration - _actionElapsed;
            _actionDirection = _overrideDirection;
            FacingDirection = _overrideDirection;
            _rollSpeed = Mathf.Max(_config.RollSpeed, _overrideDistance / Mathf.Max(remaining, TIME_EPSILON));
            _overrideDirection = 0;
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
