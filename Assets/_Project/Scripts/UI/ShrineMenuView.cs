using System.Collections.Generic;
using Sightless.Core;
using Sightless.Input;
using Sightless.Player;
using Sightless.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Sightless.UI
{
    /// <summary>
    /// The Shrine teleport menu on the HUD canvas (GDD 5.3; DEV-14 spec B, Q8, Q9). Opens when E acts at a Shrine
    /// (<see cref="ShrineInteractor.Interacted"/>) with the Shrines touched in this loop (<see cref="ShrineMenuModel"/>).
    /// W/S or ↑/↓ choose, E / Enter / Space confirm, Esc closes (and does not pause). While open the Disciple stands still
    /// (a control lock) but the game goes on; it closes by itself if the Disciple dies or is moved to SafeGround.
    /// </summary>
    public sealed class ShrineMenuView : MonoBehaviour
    {
        /// <summary>Stick / key travel that counts as a step up or down.</summary>
        private const float STEP_THRESHOLD = 0.5f;

        [SerializeField] private ShrineInteractor interactor;
        [SerializeField] private DreamLoop loop;
        [SerializeField] private ShrineTeleporter teleporter;
        [SerializeField] private PlayerHealth health;
        [SerializeField] private InputReader input;
        [Tooltip("Optional: Esc while the menu is open must not pause (Q8).")]
        [OptionalReference]
        [SerializeField] private GameplayCursorLock cursorLock;
        [Tooltip("The menu panel (hidden while closed).")]
        [SerializeField] private GameObject panel;
        [Tooltip("One text per line, top to bottom; extra lines are hidden.")]
        [SerializeField] private Text[] lines = System.Array.Empty<Text>();
        [SerializeField] private Color normalColor = HudPalette.White;
        [SerializeField] private Color selectedColor = HudPalette.Gold;

        private readonly ShrineMenuModel _model = new ShrineMenuModel();
        private readonly List<ShrineMenuEntry> _scratch = new List<ShrineMenuEntry>();
        private InputAction _close;
        private System.Func<bool> _open;
        private System.Func<bool> _blocksPause;
        private int _openedFrame = -1;
        private int _closedByEscFrame = -1;
        private int _closedFrame = -1;
        private int _lastStep;

        /// <summary>The menu state.</summary>
        public ShrineMenuModel Model => _model;
        /// <summary>True while open.</summary>
        public bool IsOpen => _model.IsOpen;

        private void Awake()
        {
            // Still locked in the frame it closes, so the Space that confirmed does not also jump.
            _open = () => _model.IsOpen || _closedFrame == Time.frameCount;
            _blocksPause = () => _model.IsOpen || _closedByEscFrame == Time.frameCount;
            _close = new InputAction("ShrineMenuClose", InputActionType.Button);
            _close.AddBinding("<Keyboard>/escape");
            _close.AddBinding("<Gamepad>/buttonEast");
            if (panel != null) panel.SetActive(false);
        }

        private void OnEnable()
        {
            if (_open == null) Awake();
            if (interactor != null) interactor.Interacted += Open;
            if (input != null)
            {
                input.InteractPressed += OnConfirmPressed;
                input.JumpPressed += OnJumpPressed;
            }
            if (health != null) health.AddControlLock(_open);
            if (cursorLock != null) cursorLock.AddPauseBlock(_blocksPause);
            _close.performed += OnClosePressed;
            _close.Enable();
        }

        private void OnDisable()
        {
            if (interactor != null) interactor.Interacted -= Open;
            if (input != null)
            {
                input.InteractPressed -= OnConfirmPressed;
                input.JumpPressed -= OnJumpPressed;
            }
            if (health != null) health.RemoveControlLock(_open);
            if (cursorLock != null) cursorLock.RemovePauseBlock(_blocksPause);
            _close.performed -= OnClosePressed;
            _close.Disable();
        }

        private void OnDestroy() => _close?.Dispose();

        /// <summary>Opens the menu standing at <paramref name="here"/>.</summary>
        public void Open(Shrine here)
        {
            if (loop == null || here == null || (teleporter != null && teleporter.IsTeleporting)) return;
            _scratch.Clear();
            foreach (Shrine s in loop.Shrines)
                if (s != null && (loop.State.IsShrineTouched(s.Id) || s == here))
                    _scratch.Add(new ShrineMenuEntry(s.Id, s.DisplayName, s.Order));
            _model.Open(_scratch, here.Id);
            _openedFrame = Time.frameCount;
            _lastStep = 0;
            Redraw();
        }

        /// <summary>Moves the selection (−1 up, +1 down).</summary>
        public void Move(int direction)
        {
            _model.Move(direction);
            Redraw();
        }

        /// <summary>Confirms the line selected: teleport, or close on "(here)".</summary>
        public void Confirm()
        {
            if (!_model.IsOpen) return;
            ShrineMenuAction a = _model.Confirm(out string id);
            _closedFrame = Time.frameCount;
            Shrine target = a == ShrineMenuAction.Teleport ? loop.FindShrine(id) : null;
            if (target != null && teleporter != null) teleporter.Begin(target.StandPoint);
            Redraw();
        }

        /// <summary>Closes without choosing.</summary>
        public void Close()
        {
            if (_model.IsOpen) _closedFrame = Time.frameCount;
            _model.Close();
            Redraw();
        }

        private void OnConfirmPressed()
        {
            if (_model.IsOpen && _openedFrame != Time.frameCount) Confirm(); // not the press that opened it
        }

        private void OnJumpPressed(double _) => OnConfirmPressed();

        private void OnClosePressed(InputAction.CallbackContext ctx)
        {
            if (!_model.IsOpen) return;
            _closedByEscFrame = Time.frameCount;
            Close();
        }

        private void Update()
        {
            if (!_model.IsOpen) return;
            if (health != null && !health.IsPlaying)
            {
                Close(); // died or fell while choosing
                return;
            }
            float y = input != null ? input.Move.y : 0f;
            int step = y > STEP_THRESHOLD ? -1 : y < -STEP_THRESHOLD ? 1 : 0; // up = towards the top of the list
            if (step != 0 && step != _lastStep) Move(step);
            _lastStep = step;
        }

        private void Redraw()
        {
            if (panel != null && panel.activeSelf != _model.IsOpen) panel.SetActive(_model.IsOpen);
            for (int i = 0; i < lines.Length; i++)
            {
                Text t = lines[i];
                if (t == null) continue;
                bool used = _model.IsOpen && i < _model.Entries.Count;
                t.enabled = used;
                if (!used) continue;
                bool selected = i == _model.Selected;
                t.text = (selected ? "> " : "  ") + _model.Label(i);
                t.color = selected ? selectedColor : normalColor;
            }
        }
    }
}
