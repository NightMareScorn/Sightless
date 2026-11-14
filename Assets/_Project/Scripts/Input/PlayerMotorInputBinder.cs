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
    /// <see cref="PlayerMotor.PressJump"/> (the motor turns it into a drop-through when Down is
    /// held on a one-way platform), Jump held → <see cref="PlayerMotor.SetJumpHeld"/>, Down held →
    /// <see cref="PlayerMotor.SetDownHeld"/>, Dodge press → <see cref="PlayerMotor.PressDodge"/>
    /// (roll on the ground, air-dash in the air, GDD 2.2).
    /// </para>
    /// <para>
    /// TODO(DEV-dive, P1): StrikePressed while DownHeld in air → dive (GDD 2.5, P1). Parry, Strike, Tap, Tea and
    /// Interact go to the combat / state machine / Echo / health / interaction systems, not to the motor.
    /// </para>
    /// </summary>
    [RequireComponent(typeof(PlayerMotor))]
    public sealed class PlayerMotorInputBinder : MonoBehaviour
    {
        [Tooltip("Input source. If empty, an InputReader on this GameObject is used.")]
        [SerializeField] private InputReader reader;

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
        }

        private void OnDisable()
        {
            if (reader == null) return;
            reader.JumpPressed -= OnJumpPressed;
            reader.DodgePressed -= OnDodgePressed;
            if (_motor != null)
            {
                _motor.SetMoveInput(0f);
                _motor.SetJumpHeld(false);
                _motor.SetDownHeld(false);
            }
        }

        private void Update()
        {
            _motor.SetMoveInput(Mathf.Clamp(reader.Move.x, -1f, 1f));
            _motor.SetJumpHeld(reader.JumpHeld);
            _motor.SetDownHeld(reader.DownHeld);
        }

        private void OnJumpPressed(double pressDspTime)
        {
            // Down must reach the motor before the press so a drop-through is recognised this frame.
            _motor.SetDownHeld(reader.DownHeld);
            _motor.PressJump();
        }

        private void OnDodgePressed(double pressDspTime) => _motor.PressDodge();
    }
}
