using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Sightless.Input
{
    /// <summary>
    /// Hides and locks the OS cursor while the game is played, and shows it again on pause
    /// (GD-06 KB+M: the mouse only clicks, it never aims). Esc toggles the pause state here
    /// until the real pause menu exists; that menu should call <see cref="SetPaused"/>.
    /// This component only owns the cursor: it does not stop time and knows nothing about
    /// combat.
    /// <para>
    /// <see cref="InputReader"/> adds it to its GameObject when missing, so every scene that
    /// reads player input gets the same behaviour.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameplayCursorLock : MonoBehaviour
    {
        [Tooltip("Toggles the pause state for the cursor. Left without bindings, it uses Esc and gamepad Start.")]
        [SerializeField] private InputAction pauseToggle = new InputAction(
            "PauseToggle", InputActionType.Button);

        private bool _paused;
        private bool _hasFocus = true;
        private readonly System.Collections.Generic.List<Func<bool>> _pauseBlocks = new System.Collections.Generic.List<Func<bool>>();

        /// <summary>Raised when the pause state changes; argument is the new state.</summary>
        public event Action<bool> PausedChanged;

        /// <summary>True while paused (cursor visible).</summary>
        public bool Paused => _paused;

        /// <summary>
        /// Adds a source that keeps Esc / Start from toggling the pause while it returns true (DEV-14 Q8: while the Shrine
        /// menu is open, Esc only closes the menu). Same pattern as <c>PlayerHealth.AddControlLock</c>.
        /// </summary>
        public void AddPauseBlock(Func<bool> source)
        {
            if (source != null && !_pauseBlocks.Contains(source)) _pauseBlocks.Add(source);
        }

        /// <summary>Removes a source added with <see cref="AddPauseBlock"/>.</summary>
        public void RemovePauseBlock(Func<bool> source) => _pauseBlocks.Remove(source);

        /// <summary>True while a source added with <see cref="AddPauseBlock"/> holds.</summary>
        public bool IsPauseBlocked
        {
            get
            {
                for (int i = 0; i < _pauseBlocks.Count; i++)
                    if (_pauseBlocks[i]()) return true;
                return false;
            }
        }

        /// <summary>Esc / Start pressed: toggles the pause unless a block holds (tests call it directly).</summary>
        public void PressPauseToggle()
        {
            if (!IsPauseBlocked) SetPaused(!_paused);
        }

        /// <summary>Sets the pause state and applies the cursor rule.</summary>
        public void SetPaused(bool paused)
        {
            if (_paused == paused) return;
            _paused = paused;
            Apply();
            PausedChanged?.Invoke(_paused);
        }

        private void Awake()
        {
            if (pauseToggle.bindings.Count == 0)
            {
                pauseToggle.AddBinding("<Keyboard>/escape");
                pauseToggle.AddBinding("<Gamepad>/start");
            }
        }

        private void OnEnable()
        {
            pauseToggle.performed += OnPauseToggle;
            pauseToggle.Enable();
            Apply();
        }

        private void OnDisable()
        {
            pauseToggle.Disable();
            pauseToggle.performed -= OnPauseToggle;
            Release();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            _hasFocus = hasFocus;
            Apply();
        }

        private void OnPauseToggle(InputAction.CallbackContext ctx) => PressPauseToggle();

        private void Apply()
        {
            if (CursorPolicy.ShouldLock(_paused, _hasFocus))
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            else
            {
                Release();
            }
        }

        private static void Release()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
