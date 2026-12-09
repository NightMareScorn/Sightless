using Sightless.Combat;
using Sightless.Core;
using Sightless.Player;
using UnityEngine;

namespace Sightless.Input
{
    /// <summary>
    /// Glue from <see cref="InputReader"/> to <see cref="PlayerMotor"/> (DEV-04). Replaces the
    /// DEV-02 stopgap <c>MotorDebugInput</c>; do not put both on the same Player or the motor
    /// receives input twice.
    /// <para>
    /// Move.x → <see cref="PlayerMotor.SetMoveInput"/>, Jump press →
    /// <see cref="PlayerMotor.PressJump"/>, Jump held → <see cref="PlayerMotor.SetJumpHeld"/>, Down held →
    /// <see cref="PlayerMotor.SetDownHeld"/>, Dodge press → <see cref="PlayerMotor.PressDodge"/>
    /// (roll on the ground, air-dash in the air, GDD 2.2).
    /// </para>
    /// <para>
    /// With a <see cref="PlayerStrike"/> (DEV-07): while a ground Strike runs the Disciple does not walk, turn
    /// or jump (jump does not cancel Recovery, user decision Q6) during Startup and Active; walking (A/D) in Recovery
    /// cancels it and walks at once (GDD 2.5, V3; also when A/D was held before the Strike). Dodge (GDD 2.5, T1) cancels the Strike in Startup or
    /// Recovery and rolls at once; pressed in Active it starts when Active ends. A Dodge that cannot start (cooldown,
    /// mid-dodge; S2) leaves the Strike alone.
    /// </para>
    /// <para>
    /// TODO(DEV-dive, P1): StrikePressed while DownHeld in air → dive (GDD 2.5, P1). Parry, Strike, Tap, Tea and
    /// Interact go to the combat / state machine / Echo / health / interaction systems, not to the motor.
    /// </para>
    /// <para>
    /// With a <see cref="PlayerHealth"/> (DEV-08): while it locks the controls (0.4 s of drinking Tea, the death time, the
    /// move back to SafeGround) walking, jumping and Dodge do nothing; presses are dropped, not buffered.
    /// </para>
    /// </summary>
    [RequireComponent(typeof(PlayerMotor))]
    public sealed class PlayerMotorInputBinder : MonoBehaviour
    {
        [Tooltip("Input source. If empty, an InputReader on this GameObject is used.")]
        [SerializeField] private InputReader reader;

        [Tooltip("Optional: the player's Strike, which locks walking and delays or cancels Dodge (DEV-07).")]
        [OptionalReference]
        [SerializeField] private PlayerStrike strike;

        [Tooltip("Optional: the player's health, which locks every control while drinking Tea, dying or returning to SafeGround (DEV-08).")]
        [OptionalReference]
        [SerializeField] private PlayerHealth health;

        private PlayerMotor _motor;

        private void Awake()
        {
            _motor = GetComponent<PlayerMotor>();
            if (reader == null && !TryGetComponent(out reader))
            {
                Debug.LogError($"{nameof(PlayerMotorInputBinder)} on {name} has no {nameof(InputReader)}.", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            if (reader == null) return;
            reader.JumpPressed += OnJumpPressed;
            reader.DodgePressed += OnDodgePressed;
            if (strike != null) strike.DodgeReleased += OnDodgeReleased;
        }

        private void OnDisable()
        {
            if (reader == null) return;
            reader.JumpPressed -= OnJumpPressed;
            reader.DodgePressed -= OnDodgePressed;
            if (strike != null) strike.DodgeReleased -= OnDodgeReleased;
            if (_motor != null)
            {
                _motor.SetMoveInput(0f);
                _motor.SetJumpHeld(false);
                _motor.SetDownHeld(false);
            }
        }

        private void Update()
        {
            float moveX = Mathf.Clamp(reader.Move.x, -1f, 1f);
            if (HealthLocksControls)
            {
                // Drinking (in the air: gravity only, no steering), dying, returning to SafeGround (DEV-08).
                _motor.SetMoveInput(0f);
                _motor.SetJumpHeld(false);
                _motor.SetDownHeld(false);
                return;
            }
            if (strike != null) strike.ApplyMoveInput(moveX); // A/D cancels a ground Strike's Recovery (V3)
            bool locked = StrikeLocksMovement;
            _motor.SetMoveInput(locked ? 0f : moveX);
            _motor.SetJumpHeld(reader.JumpHeld);
            _motor.SetDownHeld(reader.DownHeld);
        }

        private bool StrikeLocksMovement => strike != null && strike.BlocksGroundMovement;
        private bool HealthLocksControls => health != null && health.ControlsLocked;

        private void OnJumpPressed(double pressDspTime)
        {
            if (StrikeLocksMovement || HealthLocksControls) return;
            _motor.PressJump();
        }

        private void OnDodgePressed(double pressDspTime)
        {
            if (HealthLocksControls) return; // ignored, not buffered (DEV-08)
            // A press that cannot start a dodge still reaches the motor (it keeps it for a hard landing).
            if (strike != null && _motor.CanStartDodge
                && strike.PressDodge(pressDspTime) == StrikeDodgeResult.Deferred) return;
            _motor.PressDodge();
        }

        private void OnDodgeReleased() => _motor.PressDodge();
    }
}
