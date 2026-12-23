using System;
using UnityEngine;

namespace Sightless.Player
{
    /// <summary>
    /// Kinematic character motor of the Disciple (DEV-02, DEV-03; GDD 2.1, 2.2, 2.8). Runs
    /// <see cref="PlayerMovementModel"/> and <see cref="KinematicMover2D"/> in FixedUpdate
    /// and moves a kinematic Rigidbody2D. The motor never reads devices; input arrives through
    /// <see cref="SetMoveInput"/>, <see cref="PressJump"/>, <see cref="SetJumpHeld"/>,
    /// <see cref="PressDodge"/> and <see cref="SetDownHeld"/>.
    /// The transform origin is the Disciple's feet (sprite pivot Bottom).
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
    public sealed class PlayerMotor : MonoBehaviour
    {
        [Tooltip("Movement values (GDD 2.1, 2.2, 2.8).")]
        [SerializeField] private PlayerMovementConfig config;

        [Tooltip("Layers that block the Disciple. One-way platforms use PlatformEffector2D (Use One Way); enemy bodies carry RollThroughBody.")]
        [SerializeField] private LayerMask collisionMask = ~0;

        private Rigidbody2D _body;
        private BoxCollider2D _box;
        private PlayerMovementModel _model;
        private KinematicMover2D _mover;
        private Physics2DBoxCaster _caster;

        private float _moveX;
        private bool _jumpPressed;
        private bool _jumpHeld;
        private bool _dodgePressed;
        private bool _downHeld;

        /// <summary>A jump started; the argument is true for the double jump.</summary>
        public event Action<bool> Jumped;

        /// <summary>The Disciple touched ground; the argument is the fall height in units (peak to landing).</summary>
        public event Action<float> Landed;

        /// <summary>A Dodge started: <see cref="MovementAction.Roll"/> on the ground or <see cref="MovementAction.AirDash"/> in the air.</summary>
        public event Action<MovementAction> DodgeStarted;

        /// <summary>Holding Down dropped through a one-way platform.</summary>
        public event Action DroppedThrough;

        /// <summary>A fall higher than the hard-landing height ended in a stagger.</summary>
        public event Action HardLanded;

        /// <summary>Current velocity, u/s.</summary>
        public Vector2 Velocity => _model.Velocity;

        /// <summary>True while standing on ground.</summary>
        public bool IsGrounded => _model.IsGrounded;

        /// <summary>1 facing right, -1 facing left.</summary>
        public int FacingDirection => _model.FacingDirection;

        /// <summary>The action the Disciple is locked into (roll, air-dash, hard landing) or None.</summary>
        public MovementAction CurrentAction => _model.CurrentAction;

        /// <summary>Body centre x (u).</summary>
        public float CenterX => _body != null ? _body.position.x + _box.offset.x : transform.position.x;

        /// <summary>
        /// Where the body centre would be <paramref name="seconds"/> after a Dodge pressed now starts (DEV-07 T7): a roll
        /// on the ground, an air-dash in the air, in the direction <see cref="PlayerMovementModel.DodgeDirectionFor"/>
        /// gives for the held input. Walls and the Spearman's pull are not taken into account.
        /// </summary>
        public float PredictDodgeCenterX(float seconds)
        {
            bool ground = _model.IsGrounded;
            return PlayerMovementModel.PredictDodgeX(CenterX, _model.DodgeDirectionFor(_moveX),
                ground ? config.RollDistance : config.AirDashDistance,
                ground ? config.RollDuration : config.AirDashDuration, seconds);
        }

        /// <summary>True during a roll or air-dash.</summary>
        public bool IsDodging => _model != null && _model.IsDodging;

        /// <summary>True when a Dodge press is waiting for the next fixed step (it may still fail to start).</summary>
        public bool DodgePending => _dodgePressed;

        /// <summary>True when a Dodge pressed now would start one (see <see cref="PlayerMovementModel.CanStartDodge"/>).</summary>
        public bool CanStartDodge => _model != null && _model.CanStartDodge;

        /// <summary>True during roll or air-dash i-frames (GDD 2.2). Combat ignores hits while true.</summary>
        public bool IsInvulnerable => _model.IsInvulnerable;

        /// <summary>True while enemy bodies (<see cref="RollThroughBody"/>) do not block the Disciple.</summary>
        public bool IsPassingThroughEnemies => _caster != null && _caster.IgnoreRollThroughBodies;

        /// <summary>The config in use.</summary>
        public PlayerMovementConfig Config => config;

        /// <summary>Set by a HazardAssistZone: extends coyote time near pits and spikes (GDD 2.8).</summary>
        public bool NearHazard
        {
            get => _model.NearHazard;
            set => _model.NearHazard = value;
        }

        /// <summary>Sets the horizontal axis, -1 to 1. Holds until changed.</summary>
        public void SetMoveInput(float moveX) => _moveX = moveX;

        /// <summary>The horizontal move input last set (−1…1).</summary>
        public float MoveInput => _moveX;

        /// <summary>
        /// Registers a jump press; consumed by the next fixed step (and buffered by the model).
        /// </summary>
        public void PressJump() => _jumpPressed = true;

        /// <summary>Sets whether jump is held (releasing early shortens the jump).</summary>
        public void SetJumpHeld(bool held) => _jumpHeld = held;

        /// <summary>
        /// Registers a Dodge press (one button, GDD 2.2): a roll on the ground, an air-dash in
        /// the air (once per airtime). Direction is the held horizontal input, else facing.
        /// Consumed by the next fixed step; ignored during cooldown or another action (no buffer).
        /// </summary>
        public void PressDodge() => _dodgePressed = true;

        /// <summary>
        /// A roll pulled through an enemy (DEV-07; GDD 5.6, S3; since DEV-28 no ordinary enemy asks for it, kept for
        /// bosses, user decision Q5): when the roll points at the enemy at
        /// <paramref name="enemyX"/> and it is within <paramref name="maxPullDistance"/>, the roll goes far enough to
        /// come out behind it, in the usual roll time. Rolling away, standing farther, or in the air: unchanged.
        /// </summary>
        /// <returns>The roll distance requested, or 0 when not applied.</returns>
        public float RequestDodgeThrough(float enemyX, float enemyHalfWidth, float margin, float maxPullDistance)
        {
            if (!_model.IsGrounded) return 0f;
            float dx = enemyX - (_body.position.x + _box.offset.x);
            if (!PlayerMovementModel.ShouldDodgeThrough(_model.DodgeDirectionFor(_moveX), dx, maxPullDistance)) return 0f;
            float distance = PlayerMovementModel.DodgeThroughDistance(dx, _box.size.x * 0.5f, enemyHalfWidth, margin,
                config.RollDistance);
            _model.RequestRollOverride(dx < 0f ? -1 : 1, distance);
            return distance;
        }

        /// <summary>Sets whether Down is held. Held long enough on a one-way platform, it drops through (GDD 2.9).</summary>
        public void SetDownHeld(bool held) => _downHeld = held;

        /// <summary>
        /// True while frozen (DEV-08: the death time, the move back to SafeGround): no movement, no gravity, input ignored.
        /// </summary>
        public bool IsFrozen { get; private set; }

        /// <summary>
        /// Speed (u/s) of the scripted walk moving the frozen Disciple (<see cref="WalkFrozen"/>), 0 otherwise. For the
        /// animation only: <see cref="Velocity"/> stays the motor's own.
        /// </summary>
        public float ScriptedWalkSpeed { get; private set; }

        /// <summary>Stops the Disciple where it is: velocity and any action cleared, fixed steps skipped until <see cref="Unfreeze"/>.</summary>
        public void Freeze()
        {
            LocomotionSample?.Invoke(0f, default, false);
            IsFrozen = true;
            ScriptedWalkSpeed = 0f;
            _jumpPressed = false;
            _dodgePressed = false;
            if (_model != null) _model.ResetState(grounded: _model.IsGrounded);
            if (_caster != null) _caster.IgnoreRollThroughBodies = false;
        }

        /// <summary>Moves again from rest (after a respawn or a move to SafeGround).</summary>
        public void Unfreeze()
        {
            IsFrozen = false;
            ScriptedWalkSpeed = 0f;
            _jumpPressed = false;
            _dodgePressed = false;
        }

        /// <summary>Turns the Disciple to face <paramref name="direction"/> (sign; LD-01 scripted walks).</summary>
        public void Face(int direction) => _model?.Face(direction);

        /// <summary>Moves the feet to <paramref name="feetPosition"/> and clears velocity and any action, e.g. on respawn.</summary>
        public void Teleport(Vector2 feetPosition)
        {
            LocomotionSample?.Invoke(0f, feetPosition, false);
            _body.position = feetPosition;
            transform.position = feetPosition;
            _model.ResetState(grounded: false);
            _caster.IgnoreRollThroughBodies = false;
            ScriptedWalkSpeed = 0f;
        }

        /// <summary>
        /// A scripted walk while frozen (LD-01 / ART-05: the Disciple led into the hall, rushing to the Elder): moves the feet to
        /// <paramref name="feetPosition"/> on the ground, standing (unlike <see cref="Teleport"/>, which leaves it in the
        /// air until the next fixed step, and a frozen motor takes none), and reports <paramref name="walkSpeed"/> as
        /// <see cref="ScriptedWalkSpeed"/> until it is unfrozen or stops (speed 0).
        /// </summary>
        public void WalkFrozen(Vector2 feetPosition, float walkSpeed)
        {
            LocomotionSample?.Invoke(0f, feetPosition, false);
            _body.position = feetPosition;
            transform.position = feetPosition;
            _model.ResetState(grounded: true);
            _caster.IgnoreRollThroughBodies = false;
            ScriptedWalkSpeed = Mathf.Abs(walkSpeed);
        }

        private void Awake()
        {
            if (config == null)
            {
                Debug.LogError($"{nameof(PlayerMotor)} on {name} has no {nameof(PlayerMovementConfig)}.", this);
                enabled = false;
                return;
            }

            _body = GetComponent<Rigidbody2D>();
            _box = GetComponent<BoxCollider2D>();
            _body.bodyType = RigidbodyType2D.Kinematic;
            _body.interpolation = RigidbodyInterpolation2D.Interpolate;

            _model = new PlayerMovementModel(config);
            _caster = new Physics2DBoxCaster(_body, collisionMask);
            _mover = new KinematicMover2D(_caster, _box.size, config);
            _model.Jumped += OnModelJumped;
            _model.Landed += OnModelLanded;
            _model.DodgeStarted += OnModelDodgeStarted;
            _model.DroppedThrough += OnModelDroppedThrough;
            _model.HardLanded += OnModelHardLanded;
        }

        private void OnDestroy()
        {
            if (_model == null) return;
            _model.Jumped -= OnModelJumped;
            _model.Landed -= OnModelLanded;
            _model.DodgeStarted -= OnModelDodgeStarted;
            _model.DroppedThrough -= OnModelDroppedThrough;
            _model.HardLanded -= OnModelHardLanded;
        }

        /// <summary>Reports actual horizontal movement, feet position and grounded locomotion eligibility.</summary>
        public event System.Action<float, Vector2, bool> LocomotionSample;

        /// <summary>True when a motor step is regular ground locomotion.</summary>
        public static bool IsFootstepMovement(bool startedGrounded, bool endedGrounded, MovementAction action) =>
            startedGrounded && endedGrounded && action == MovementAction.None;

        private void FixedUpdate()
        {
            if (IsFrozen) return;
            var input = new MovementInput
            {
                MoveX = _moveX,
                JumpPressed = _jumpPressed,
                JumpHeld = _jumpHeld,
                DodgePressed = _dodgePressed,
                DownHeld = _downHeld,
            };
            _jumpPressed = false;
            _dodgePressed = false;

            Vector2 offset = _box.offset;
            Vector2 center = _body.position + offset;

            bool startedGrounded = _model.IsGrounded;
            Vector2 delta = _model.Tick(input, Time.fixedDeltaTime);
            UpdateRollThrough(center);

            MoveResult result = _mover.Move(center, delta, airborne: !_model.IsGrounded, includeOneWay: !_model.IsDroppingThrough);
            MovementAction action = _model.CurrentAction;
            _model.ApplyCollisions(result);
            bool eligible = IsFootstepMovement(startedGrounded, result.Grounded, action)
                && _model.CurrentAction == MovementAction.None;
            LocomotionSample?.Invoke(result.Position.x - center.x, result.Position - offset, eligible);

            _body.MovePosition(result.Position - offset);
        }

        /// <summary>
        /// Enemy bodies are ignored for the whole roll, and afterwards until the Disciple no
        /// longer overlaps one, so a roll that ends inside an enemy cannot get stuck.
        /// </summary>
        private void UpdateRollThrough(Vector2 center)
        {
            bool ignore = _model.PassesThroughEnemies;
            if (!ignore && _caster.IgnoreRollThroughBodies)
            {
                Vector2 inner = _box.size - Vector2.one * (2f * config.SkinWidth);
                ignore = _caster.OverlapsRollThroughBody(center, inner);
            }

            _caster.IgnoreRollThroughBodies = ignore;
        }

        private void OnModelJumped(bool isAirJump) => Jumped?.Invoke(isAirJump);
        private void OnModelLanded(float fallHeight) => Landed?.Invoke(fallHeight);
        private void OnModelDodgeStarted(MovementAction kind) => DodgeStarted?.Invoke(kind);
        private void OnModelDroppedThrough() => DroppedThrough?.Invoke();
        private void OnModelHardLanded() => HardLanded?.Invoke();
    }
}
