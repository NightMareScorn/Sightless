using System;
using System.Collections.Generic;
using Sightless.Calibration;
using Sightless.Core.Timing;
using Sightless.Input;
using Sightless.Player;
using Sightless.Settings;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sightless.UI.Menu
{
    /// <summary>
    /// The pause menu (DEV-11): Esc (or pad Start) pauses through the <see cref="GameplayCursorLock"/>, the
    /// <see cref="PauseController"/> freezes the game, and this component shows <c>Resume / Settings / Calibrate / Quit to menu</c> while it is
    /// paused. Esc on the first page resumes (the cursor lock toggles); on Settings or the calibration it goes back one page, and
    /// that Esc does not also resume. Controls stay locked for the frame of the resume so the key that chose Resume is not also
    /// a Jump or an Interact. Like <see cref="PauseController"/> it is added by <see cref="InputReader"/>.
    /// <para>"Quit to menu" (DEV-17) asks first (<see cref="QuitPage"/>), then loads the main menu.</para>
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
        private bool _leaving;

        /// <summary>Loads a scene (tests replace it).</summary>
        public Action<string> LoadScene { get; set; } = SceneManager.LoadScene;

        /// <summary>The host the pages run in (null until the first pause).</summary>
        public MenuHost Host => _host;

        /// <summary>True while the menu is up.</summary>
        public bool IsOpen => _host != null && _host.IsOpen;

        private void Awake()
        {
            // Esc belongs to the page above the first one, and to the page that just went back in this frame.
            _pauseBlock = () => _host != null && (_host.Depth > 1 || _host.LastBackFrame == Time.frameCount);
            _resumeLock = () => _leaving || _resumeFrame == Time.frameCount;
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

        /// <summary>Leaves the game for the main menu: the pause ends without its sounds coming back. Works once.</summary>
        public void QuitToMenu()
        {
            if (_leaving) return;
            _leaving = true;
            if (TryGetComponent(out PauseController controller)) controller.Leave();
            LoadScene(MainMenuScreen.SCENE);
        }

        private IMenuPage CreateSettings() => new SettingsPage(GameSettings.Shared, CreateCalibration);

        private IMenuPage CreateCalibration()
        {
            DspGameClock clock = TryGetComponent(out InputReader reader) ? reader.Clock : null;
            if (clock == null) clock = FindFirstObjectByType<DspGameClock>();
            if (clock == null) clock = gameObject.AddComponent<DspGameClock>();
            return new CalibrationPage(GameSettings.Shared, clock);
        }

        /// <summary>The first page: Resume, Settings, Calibrate, Quit to menu.</summary>
        public sealed class RootPage : IMenuPage
        {
            private static readonly string[] Items = { "Resume", "Settings", "Calibrate", "Quit to menu" };
            private readonly PauseMenu _menu;
            private MenuHost _host;
            private int _selected;

            /// <summary>Creates the page.</summary>
            public RootPage(PauseMenu menu) => _menu = menu;

            /// <summary>Row the cursor is on (0 Resume, 1 Settings, 2 Calibrate, 3 Quit to menu).</summary>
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
                    case 3:
                        _host.Push(new QuitPage(_menu));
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

        /// <summary>"Quit to menu?": Yes / No, the cursor on No. No and Esc go back to the pause list.</summary>
        public sealed class QuitPage : IMenuPage
        {
            private readonly PauseMenu _menu;
            private MenuHost _host;
            private bool _yes;

            /// <summary>Creates the page.</summary>
            public QuitPage(PauseMenu menu) => _menu = menu;

            /// <summary>True while the cursor is on Yes.</summary>
            public bool IsYesSelected => _yes;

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
                _yes = !_yes;
                Redraw();
            }

            /// <inheritdoc />
            public void Confirm()
            {
                if (_yes) _menu.QuitToMenu();
                else Back();
            }

            /// <inheritdoc />
            public void Back()
            {
                if (!_menu._leaving) _host.Pop();
            }

            /// <inheritdoc />
            public void Tick(float unscaledDeltaTime) { }

            /// <inheritdoc />
            public void Exit() { }

            private void Redraw() => _host.Screen.Show("Quit to menu?", "Your progress will be lost.",
                new[] { new MenuLine("Yes", null, _yes), new MenuLine("No", null, !_yes) }, "W/S choose    E confirm    Esc back");
        }
    }
}
