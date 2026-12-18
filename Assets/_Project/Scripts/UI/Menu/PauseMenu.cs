using System;
using System.Collections.Generic;
using Sightless.Calibration;
using Sightless.Core.Timing;
using Sightless.Input;
using Sightless.Player;
using Sightless.Settings;
using UnityEngine;

namespace Sightless.UI.Menu
{
    /// <summary>
    /// The pause menu (DEV-11): Esc (or pad Start) pauses through the <see cref="GameplayCursorLock"/>, the
    /// <see cref="PauseController"/> freezes the game, and this component shows <c>Resume / Settings / Calibrate</c> while it is
    /// paused. Esc on the first page resumes (the cursor lock toggles); on Settings or the calibration it goes back one page, and
    /// that Esc does not also resume. Controls stay locked for the frame of the resume so the key that chose Resume is not also
    /// a Jump or an Interact. Like <see cref="PauseController"/> it is added by <see cref="InputReader"/>.
    /// <para>"Quit to menu" (DEV-17) is one more line of <see cref="RootPage"/> and one more host open.</para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PauseMenu : MonoBehaviour
    {
        private GameplayCursorLock _cursor;
        private MenuHost _host;
        private PlayerHealth _health;
        private Func<bool> _pauseBlock;
        private Func<bool> _resumeLock;
        private int _resumeFrame = -10;

        /// <summary>The host the pages run in (null until the first pause).</summary>
        public MenuHost Host => _host;

        /// <summary>True while the menu is up.</summary>
        public bool IsOpen => _host != null && _host.IsOpen;

        private void Awake()
        {
            // Esc belongs to the page above the first one, and to the page that just went back in this frame.
            _pauseBlock = () => _host != null && (_host.Depth > 1 || _host.LastBackFrame == Time.frameCount);
            _resumeLock = () => _resumeFrame == Time.frameCount;
        }

        private void OnEnable()
        {
            if (!TryGetComponent(out _cursor))
            {
                enabled = false;
                return;
            }
            _cursor.PausedChanged += OnPausedChanged;
            _cursor.AddPauseBlock(_pauseBlock);
            if (_cursor.Paused) Open();
        }

        private void Start()
        {
            _health = FindFirstObjectByType<PlayerHealth>();
            if (_health != null) _health.AddControlLock(_resumeLock);
        }

        private void OnDisable()
        {
            if (_cursor != null)
            {
                _cursor.PausedChanged -= OnPausedChanged;
                _cursor.RemovePauseBlock(_pauseBlock);
            }
            if (_health != null) _health.RemoveControlLock(_resumeLock);
            if (_host != null) _host.CloseAll();
        }

        private void OnPausedChanged(bool paused)
        {
            if (paused) Open();
            else Close();
        }

        /// <summary>Shows the first page.</summary>
        public void Open()
        {
            if (_host == null) _host = MenuHost.Create(transform);
            _host.Open(new RootPage(this));
        }

        /// <summary>Hides the menu (the game was resumed).</summary>
        public void Close()
        {
            _resumeFrame = Time.frameCount;
            if (_host != null) _host.CloseAll();
        }

        /// <summary>Resumes the game.</summary>
        public void Resume() => _cursor.SetPaused(false);

        private IMenuPage CreateSettings() => new SettingsPage(GameSettings.Shared, CreateCalibration);

        private IMenuPage CreateCalibration()
        {
            DspGameClock clock = TryGetComponent(out InputReader reader) ? reader.Clock : null;
            if (clock == null) clock = FindFirstObjectByType<DspGameClock>();
            if (clock == null) clock = gameObject.AddComponent<DspGameClock>();
            return new CalibrationPage(GameSettings.Shared, clock);
        }

        /// <summary>The first page: Resume, Settings, Calibrate.</summary>
        public sealed class RootPage : IMenuPage
        {
            private static readonly string[] Items = { "Resume", "Settings", "Calibrate" };
            private readonly PauseMenu _menu;
            private MenuHost _host;
            private int _selected;

            /// <summary>Creates the page.</summary>
            public RootPage(PauseMenu menu) => _menu = menu;

            /// <summary>Row the cursor is on (0 Resume, 1 Settings, 2 Calibrate).</summary>
            public int Selected => _selected;

            /// <inheritdoc />
            public void Enter(MenuHost host)
            {
                _host = host;
                Redraw();
            }

            /// <inheritdoc />
            public void Move(int x, int y)
            {
                if (y == 0) return;
                _selected = ((_selected + Math.Sign(y)) % Items.Length + Items.Length) % Items.Length;
                Redraw();
            }

            /// <inheritdoc />
            public void Confirm()
            {
                switch (_selected)
                {
                    case 0:
                        _menu.Resume();
                        break;
                    case 1:
                        _host.Push(_menu.CreateSettings());
                        break;
                    default:
                        IMenuPage calibration = _menu.CreateCalibration();
                        if (calibration != null) _host.Push(calibration);
                        break;
                }
            }

            /// <inheritdoc />
            public void Back() { } // Esc on the first page resumes: the cursor lock toggles the pause itself

            /// <inheritdoc />
            public void Tick(float unscaledDeltaTime) { }

            /// <inheritdoc />
            public void Exit() { }

            private void Redraw()
            {
                var lines = new List<MenuLine>(Items.Length);
                for (int i = 0; i < Items.Length; i++) lines.Add(new MenuLine(Items[i], null, i == _selected));
                _host.Screen.Show("Paused", null, lines, "W/S choose    E confirm    Esc resume");
            }
        }
    }
}
