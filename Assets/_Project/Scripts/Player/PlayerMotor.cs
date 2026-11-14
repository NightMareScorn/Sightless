using System;
using UnityEngine;

namespace Sightless.Player
{
    /// <summary>
    /// Kinematic character motor of the Disciple (DEV-02, DEV-03; GDD 2.1, 2.2, 2.8). Runs
    /// <see cref="PlayerMovementModel"/> and <see cref="KinematicMover2D"/> in FixedUpdate
    /// and moves a kinematic Rigidbody2D. The motor never reads devices; input arrives through
    /// <see cref="SetMoveInput"/>, <see cref="PressJump"/>, <see cref="SetJumpHeld"/>,
    /// <see cref="PressDodge"/> and <see cref="SetDownHeld"/>. Ledge grab is automatic.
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

        /// <summary>A ledge was grabbed and the climb started; the argument is the ledge side (1 right, -1 left).</summary>
        public event Action<int> LedgeClimbStarted;

        /// <summary>Down + Jump dropped through a one-way platform.</summary>
        public event Action DroppedThrough;

        /// <summary>A fall higher than the hard-landing height ended in a stagger.</summary>
        public event Action HardLanded;

        /// <summary>Current velocity, u/s.</summary>
        public Vector2 Velocity => _model.Velocity;

        /// <summary>True while standing on ground.</summary>
        public bool IsGrounded => _model.IsGrounded;

        /// <summary>1 facing right, -1 facing left.</summary>
        public int FacingDirection => _model.FacingDirection;

        /// <summary>The action the Disciple is locked into (roll, air-dash, ledge climb, hard landing) or None.</summary>
        public MovementAction CurrentAction => _model.CurrentAction;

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

        /// <summary>
        /// Registers a jump press; consumed by the next fixed step (and buffered by the model).
        /// With Down held on a one-way platform it drops through instead (GDD 2.1).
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

        /// <summary>Sets whether Down is held. Down + <see cref="PressJump"/> drops through a one-way platform.</summary>
        public void SetDownHeld(bool held) => _downHeld = held;

        /// <summary>Moves the feet to <paramref name="feetPosition"/> and clears velocity and any action, e.g. on respawn.</summary>
        public void Teleport(Vector2 feetPosition)
        {
            _body.position = feetPosition;
            transform.position = feetPosition;
            _model.ResetState(grounded: false);
            _caster.IgnoreRollThroughBodies = false;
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
            _model.LedgeClimbStarted += OnModelLedgeClimbStarted;
            _model.DroppedThrough += OnModelDroppedThrough;
            _model.HardLanded += OnModelHardLanded;
        }

        private void OnDestroy()
        {
            if (_model == null) return;
            _model.Jumped -= OnModelJumped;
            _model.Landed -= OnModelLanded;
            _model.DodgeStarted -= OnModelDodgeStarted;
            _model.LedgeClimbStarted -= OnModelLedgeClimbStarted;
            _model.DroppedThrough -= OnModelDroppedThrough;
            _model.HardLanded -= OnModelHardLanded;
        }

        private void FixedUpdate()
        {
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
            bool climbing = _model.IsClimbingLedge;

            Vector2 delta = _model.Tick(input, Time.fixedDeltaTime);
            UpdateRollThrough(center);

            // The climb path goes round the ledge corner, so it is applied without collision;
            // the zero-length move only probes for ground at the new position.
            MoveResult result = climbing
                ? _mover.Move(center + delta, Vector2.zero, airborne: false)
                : _mover.Move(center, delta, airborne: !_model.IsGrounded, includeOneWay: !_model.IsDroppingThrough);

            _model.ApplyCollisions(result);

            if (_model.CanGrabLedge(result, out int ledgeSide)
                && _mover.TryFindLedge(result.Position, ledgeSide, out Vector2 standCenter))
            {
                _model.BeginLedgeClimb(result.Position, standCenter);
            }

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
        private void OnModelLedgeClimbStarted(int side) => LedgeClimbStarted?.Invoke(side);
        private void OnModelDroppedThrough() => DroppedThrough?.Invoke();
        private void OnModelHardLanded() => HardLanded?.Invoke();
    }
}
