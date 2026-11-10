using UnityEngine;
using UnityEngine.InputSystem;

namespace Sightless.Player
{
    /// <summary>
    /// TEMPORARY input for DEV-02/DEV-03 testing: reads keyboard and gamepad directly and feeds
    /// <see cref="PlayerMotor"/>. DEV-04's PlayerMotorInputBinder replaces it; never put both on
    /// one Player. Keyboard: A/D or arrows to run, Space / W / Up to jump, S / Down for Down
    /// (Down + Jump drops through one-way platforms), Left Shift or L to Dodge, R to return to
    /// the spawn point, 1-9 to warp to <see cref="warpPoints"/>. Gamepad: left stick or d-pad,
    /// South to jump, East to Dodge.
    /// </summary>
    [RequireComponent(typeof(PlayerMotor))]
    public sealed class MotorDebugInput : MonoBehaviour
    {
        private const float STICK_DEADZONE = 0.2f;
        private const float STICK_DOWN = 0.6f;

        [Tooltip("Sandbox warp targets (feet positions) for keys 1-9.")]
        [SerializeField] private Transform[] warpPoints = new Transform[0];

        private PlayerMotor _motor;
        private Vector2 _spawn;

        private void Awake()
        {
            _motor = GetComponent<PlayerMotor>();
            _spawn = transform.position;
        }

        private void Update()
        {
            float x = 0f;
            bool pressed = false;
            bool held = false;
            bool dodge = false;
            bool down = false;

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
                pressed |= kb.spaceKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame;
                held |= kb.spaceKey.isPressed || kb.wKey.isPressed || kb.upArrowKey.isPressed;
                down |= kb.sKey.isPressed || kb.downArrowKey.isPressed;
                dodge |= kb.leftShiftKey.wasPressedThisFrame || kb.lKey.wasPressedThisFrame;
                if (kb.rKey.wasPressedThisFrame) _motor.Teleport(_spawn);
                WarpKeys(kb);
            }

            Gamepad pad = Gamepad.current;
            if (pad != null)
            {
                Vector2 stick = pad.leftStick.ReadValue();
                if (Mathf.Abs(stick.x) > STICK_DEADZONE) x += stick.x;
                x += pad.dpad.x.ReadValue();
                down |= stick.y <= -STICK_DOWN || pad.dpad.down.isPressed;
                pressed |= pad.buttonSouth.wasPressedThisFrame;
                held |= pad.buttonSouth.isPressed;
                dodge |= pad.buttonEast.wasPressedThisFrame;
            }

            _motor.SetMoveInput(Mathf.Clamp(x, -1f, 1f));
            _motor.SetDownHeld(down);
            if (pressed) _motor.PressJump();
            _motor.SetJumpHeld(held);
            if (dodge) _motor.PressDodge();
        }

        private void WarpKeys(Keyboard kb)
        {
            for (int i = 0; i < warpPoints.Length && i < 9; i++)
            {
                if (warpPoints[i] != null && kb[Key.Digit1 + i].wasPressedThisFrame)
                    _motor.Teleport(warpPoints[i].position);
            }
        }
    }
}
