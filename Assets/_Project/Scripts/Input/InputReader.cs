using System;
using Sightless.Core.Timing;
using Sightless.UI;
using Sightless.UI.Menu;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Sightless.Input
{
    /// <summary>
    /// Single entry point for player input (DEV-04, tech doc §2.1 and §2.2 "Input Reader").
    /// Reads the actions of an <see cref="InputActionAsset"/> by name and raises C# events.
    /// Press events carry the press time already mapped onto the DSP timeline
    /// (<see cref="DspGameClock.InputTimeToDsp"/>), taken from the Input System event
    /// timestamp, not from the frame in which the callback runs. Headphone latency from
    /// calibration is NOT subtracted; the judge subtracts it (GDD 2.4).
    /// <para>
    /// No buffering happens here: jump/attack buffers belong to the consumers (the motor
    /// already buffers jump), and Parry deliberately has none (GDD 2.8).
    /// Drop-through (hold Down) and Down+Strike are not separate actions: consumers check
    /// <see cref="DownHeld"/> when <see cref="JumpPressed"/> or <see cref="StrikePressed"/> fires.
    /// Counter has no button: the first Strike on a staggered enemy becomes Counter (GDD 2.5).
    /// </para>
    /// <para>
    /// Mouse buttons (Strike = left, Parry = right) are ordinary bindings of the same actions,
    /// so a click is timestamped on exactly the same path as a key press.
    /// </para>
    /// </summary>
    /// <example>
    /// <code>
    /// reader.ParryPressed += tDsp => resolver.OnParry(tDsp - calibration.AudioOffset);
    /// motor.SetMoveInput(reader.Move.x);
    /// </code>
    /// </example>
    [DefaultExecutionOrder(-900)]
    [DisallowMultipleComponent]
    public sealed class InputReader : MonoBehaviour
    {
        [Tooltip("SightlessControls.inputactions. Bindings live only in this asset.")]
        [SerializeField] private InputActionAsset actions;

        [Tooltip("Shared DSP clock used to timestamp presses. If empty, one on this GameObject is used or added.")]
        [SerializeField] private DspGameClock clock;

        [Tooltip("Analog Move counts as Down only when y <= -this and |y| > |x| (draft GD-06), so a diagonal run never drops through a platform. Digital Down bindings ignore it.")]
        [SerializeField, Range(0f, 1f)] private float stickDownThreshold = DownInputRule.DEFAULT_THRESHOLD;

        [Tooltip("Hide and lock the OS cursor while playing (GD-06 KB+M: the mouse only clicks). Adds a GameplayCursorLock if none is present.")]
        [SerializeField] private bool lockCursorWhilePlaying = true;

        private InputActionMap _map;
        private InputAction _move;
        private InputAction _down;
        private InputAction _jump;
        private InputAction _dodge;
        private InputAction _parry;
        private InputAction _strike;
        private InputAction _tap;
        private InputAction _tea;
        private InputAction _interact;

        /// <summary>Parry pressed; argument is the press time in DSP seconds.</summary>
        public event Action<double> ParryPressed;

        /// <summary>Dodge pressed; argument is the press time in DSP seconds.</summary>
        public event Action<double> DodgePressed;

        /// <summary>Strike pressed; argument is the press time in DSP seconds. Check <see cref="DownHeld"/> for the dive.</summary>
        public event Action<double> StrikePressed;

        /// <summary>Jump pressed; argument is the press time in DSP seconds.</summary>
        public event Action<double> JumpPressed;

        /// <summary>Tap pressed; argument is the press time in DSP seconds.</summary>
        public event Action<double> TapPressed;

        /// <summary>Jump released (variable jump height).</summary>
        public event Action JumpReleased;

        /// <summary>Tea pressed.</summary>
        public event Action TeaPressed;

        /// <summary>Interact pressed: E, Enter or numpad Enter (Shrine, sign Vow, advance dialogue; DEV-06 Q3).</summary>
        public event Action InteractPressed;

        /// <summary>
        /// Strike, Parry, Dodge or Tap pressed (DEV-06 spec E): the action's name (<see cref="InputActionNames"/>) and the
        /// layout of the binding that fired (null for a gamepad). Raised after the action's own event. Key icons follow it.
        /// </summary>
        public event Action<string, KeyLayout?> LayoutKeyPressed;

        /// <summary>Current movement vector; x is the run axis, -1..1.</summary>
        public Vector2 Move => _move != null && _map.enabled && !GamePause.IsPaused ? _move.ReadValue<Vector2>() : Vector2.zero;

        /// <summary>
        /// True while Down is held: a digital Down binding (S, Down arrow, d-pad down) is
        /// pressed, or the analog Move vector passes <see cref="DownInputRule"/>.
        /// </summary>
        public bool DownHeld
        {
            get
            {
                if (_down == null || !_map.enabled || GamePause.IsPaused) return false;
                if (_down.IsPressed()) return true;
                Vector2 move = _move.ReadValue<Vector2>();
                return DownInputRule.IsDown(move.x, move.y, stickDownThreshold);
            }
        }

        /// <summary>True while Jump is held.</summary>
        public bool JumpHeld => _jump != null && _map.enabled && !GamePause.IsPaused && _jump.IsPressed();

        /// <summary>True while Interact (E / Enter) is held: holding it 1 s skips dialogue already read (GDD 6.4).</summary>
        public bool InteractHeld => _interact != null && _map.enabled && !GamePause.IsPaused && _interact.IsPressed();

        /// <summary>
        /// The gameplay action called <paramref name="actionName"/> (<see cref="InputActionNames"/>), or null before Awake
        /// or when there is none. Key icons read their labels from its bindings (<see cref="KeyLayouts.Label"/>).
        /// </summary>
        public InputAction FindAction(string actionName) => _map?.FindAction(actionName);

        /// <summary>The clock press times are mapped with.</summary>
        public DspGameClock Clock => clock;

        private void Awake()
        {
            if (clock == null && !TryGetComponent(out clock))
            {
                Debug.LogWarning($"{nameof(InputReader)} on {name} has no {nameof(DspGameClock)}; adding one.", this);
                clock = gameObject.AddComponent<DspGameClock>();
            }

            if (lockCursorWhilePlaying && Application.isPlaying)
            {
                if (!TryGetComponent(out GameplayCursorLock _)) gameObject.AddComponent<GameplayCursorLock>();
                if (!TryGetComponent(out PauseController _)) gameObject.AddComponent<PauseController>(); // freeze (DEV-11)
                if (!TryGetComponent(out PauseMenu _)) gameObject.AddComponent<PauseMenu>(); // Resume / Settings / Calibrate / Quit to menu
            }

            if (actions == null)
            {
                Debug.LogError($"{nameof(InputReader)} on {name} has no {nameof(InputActionAsset)}.", this);
                enabled = false;
                return;
            }

            _map = actions.FindActionMap(InputActionNames.GAMEPLAY_MAP, throwIfNotFound: true);
            _move = _map.FindAction(InputActionNames.MOVE, throwIfNotFound: true);
            _down = _map.FindAction(InputActionNames.DOWN, throwIfNotFound: true);
            _jump = _map.FindAction(InputActionNames.JUMP, throwIfNotFound: true);
            _dodge = _map.FindAction(InputActionNames.DODGE, throwIfNotFound: true);
            _parry = _map.FindAction(InputActionNames.PARRY, throwIfNotFound: true);
            _strike = _map.FindAction(InputActionNames.STRIKE, throwIfNotFound: true);
            _tap = _map.FindAction(InputActionNames.TAP, throwIfNotFound: true);
            _tea = _map.FindAction(InputActionNames.TEA, throwIfNotFound: true);
            _interact = _map.FindAction(InputActionNames.INTERACT, throwIfNotFound: true);
        }

        private void OnEnable()
        {
            if (_map == null) return;

            _jump.performed += OnJumpPerformed;
            _jump.canceled += OnJumpCanceled;
            _dodge.performed += OnDodgePerformed;
            _parry.performed += OnParryPerformed;
            _strike.performed += OnStrikePerformed;
            _tap.performed += OnTapPerformed;
            _tea.performed += OnTeaPerformed;
            _interact.performed += OnInteractPerformed;
            _map.Enable();
        }

        private void OnDisable()
        {
            if (_map == null) return;

            _map.Disable();
            _jump.performed -= OnJumpPerformed;
            _jump.canceled -= OnJumpCanceled;
            _dodge.performed -= OnDodgePerformed;
            _parry.performed -= OnParryPerformed;
            _strike.performed -= OnStrikePerformed;
            _tap.performed -= OnTapPerformed;
            _tea.performed -= OnTeaPerformed;
            _interact.performed -= OnInteractPerformed;
        }

        // ctx.time is the Input System event timestamp (Time.realtimeSinceStartupAsDouble timeline).
        private double ToDsp(in InputAction.CallbackContext ctx) => clock.InputTimeToDsp(ctx.time);

        // While the game is paused (the pause menu is up, DEV-11) no press reaches the game: the menus read the keys themselves.
        private void OnJumpPerformed(InputAction.CallbackContext ctx)
        {
            if (!GamePause.IsPaused) JumpPressed?.Invoke(ToDsp(ctx));
        }
        private void OnJumpCanceled(InputAction.CallbackContext ctx) => JumpReleased?.Invoke();
        private void OnDodgePerformed(InputAction.CallbackContext ctx)
        {
            if (GamePause.IsPaused) return;
            DodgePressed?.Invoke(ToDsp(ctx));
            RaiseLayout(InputActionNames.DODGE, ctx);
        }

        private void OnParryPerformed(InputAction.CallbackContext ctx)
        {
            if (GamePause.IsPaused) return;
            ParryPressed?.Invoke(ToDsp(ctx));
            RaiseLayout(InputActionNames.PARRY, ctx);
        }

        private void OnStrikePerformed(InputAction.CallbackContext ctx)
        {
            if (GamePause.IsPaused) return;
            StrikePressed?.Invoke(ToDsp(ctx));
            RaiseLayout(InputActionNames.STRIKE, ctx);
        }

        private void OnTapPerformed(InputAction.CallbackContext ctx)
        {
            if (GamePause.IsPaused) return;
            TapPressed?.Invoke(ToDsp(ctx));
            RaiseLayout(InputActionNames.TAP, ctx);
        }

        private void RaiseLayout(string actionName, in InputAction.CallbackContext ctx) =>
            LayoutKeyPressed?.Invoke(actionName, KeyLayouts.LayoutOf(ctx.action, ctx.control));
        private void OnTeaPerformed(InputAction.CallbackContext ctx)
        {
            if (!GamePause.IsPaused) TeaPressed?.Invoke();
        }

        private void OnInteractPerformed(InputAction.CallbackContext ctx)
        {
            if (!GamePause.IsPaused) InteractPressed?.Invoke();
        }
    }
}
