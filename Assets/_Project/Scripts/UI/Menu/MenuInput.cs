using System;
using UnityEngine.InputSystem;

namespace Sightless.UI.Menu
{
    /// <summary>
    /// Keyboard (and pad) input of the menus (DEV-11): W/S or ↑/↓ move, A/D or ←/→ change a value, E / Enter / Space confirm,
    /// Esc (pad: East) goes back. Reads its own actions, so it works while the game's own input is held back by the pause.
    /// Enabled only while a menu is open: a press that opened the menu is not seen by it.
    /// </summary>
    public sealed class MenuInput : IDisposable
    {
        private readonly InputAction _up = Button("<Keyboard>/w", "<Keyboard>/upArrow", "<Gamepad>/dpad/up", "<Gamepad>/leftStick/up");
        private readonly InputAction _down = Button("<Keyboard>/s", "<Keyboard>/downArrow", "<Gamepad>/dpad/down", "<Gamepad>/leftStick/down");
        private readonly InputAction _left = Button("<Keyboard>/a", "<Keyboard>/leftArrow", "<Gamepad>/dpad/left", "<Gamepad>/leftStick/left");
        private readonly InputAction _right = Button("<Keyboard>/d", "<Keyboard>/rightArrow", "<Gamepad>/dpad/right", "<Gamepad>/leftStick/right");
        private readonly InputAction _confirm = Button("<Keyboard>/e", "<Keyboard>/enter", "<Keyboard>/numpadEnter", "<Keyboard>/space", "<Gamepad>/buttonSouth");
        private readonly InputAction _back = Button("<Keyboard>/escape", "<Gamepad>/buttonEast");

        /// <summary>A step: x = -1 left, +1 right; y = -1 up, +1 down (list order).</summary>
        public event Action<int, int> Moved;
        /// <summary>E / Enter / Space.</summary>
        public event Action Confirmed;
        /// <summary>Esc.</summary>
        public event Action Backed;

        /// <summary>True while listening.</summary>
        public bool IsEnabled { get; private set; }

        /// <summary>Creates the input (not listening yet).</summary>
        public MenuInput()
        {
            _up.performed += _ => Moved?.Invoke(0, -1);
            _down.performed += _ => Moved?.Invoke(0, 1);
            _left.performed += _ => Moved?.Invoke(-1, 0);
            _right.performed += _ => Moved?.Invoke(1, 0);
            _confirm.performed += _ => Confirmed?.Invoke();
            _back.performed += _ => Backed?.Invoke();
        }

        private static InputAction Button(params string[] paths)
        {
            var a = new InputAction(type: InputActionType.Button);
            foreach (string p in paths) a.AddBinding(p);
            return a;
        }

        /// <summary>Starts listening.</summary>
        public void Enable()
        {
            if (IsEnabled) return;
            IsEnabled = true;
            foreach (InputAction a in All()) a.Enable();
        }

        /// <summary>Stops listening.</summary>
        public void Disable()
        {
            if (!IsEnabled) return;
            IsEnabled = false;
            foreach (InputAction a in All()) a.Disable();
        }

        private InputAction[] All() => new[] { _up, _down, _left, _right, _confirm, _back };

        /// <inheritdoc />
        public void Dispose()
        {
            Disable();
            foreach (InputAction a in All()) a.Dispose();
        }
    }
}
