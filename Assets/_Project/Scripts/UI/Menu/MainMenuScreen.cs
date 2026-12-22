using System;
using System.Collections.Generic;
using Sightless.Calibration;
using Sightless.Core.Timing;
using Sightless.Settings;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sightless.UI.Menu
{
    /// <summary>
    /// The main menu (DEV-17), the one component of the MainMenu scene and the first page of its <see cref="MenuHost"/>:
    /// Begin / Settings / Credits / Quit under the title. Begin fades to black and loads the game; on the first launch
    /// (<see cref="GameSettings.Calibrated"/> not set) it opens the calibration first, and finishing or skipping that starts
    /// the game. A calibration opened from Settings only goes back to Settings. Once the game is starting no key does anything.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MainMenuScreen : MonoBehaviour, IMenuPage, IMenuSoundControl
    {
        /// <summary>Name of the scene (the pause menu and the ending load it).</summary>
        public const string SCENE = "MainMenu";

        private const int FADE_ORDER = 600; // over the menu canvas (500)
        private static readonly string[] Items = { "Begin", "Settings", "Credits", "Quit" };

        [Tooltip("Scene loaded by Begin (it is in the build settings).")]
        [SerializeField] private string gameScene = "Prologue";
        [Tooltip("The credits text: \"# \" starts a heading.")]
        [SerializeField] private TextAsset credits;
        [Tooltip("Fade to black before the game loads, s.")]
        [SerializeField, Min(0.01f)] private float beginFadeSeconds = 0.5f;

        private GameSettings _settings;
        private DspGameClock _clock;
        private MenuHost _host;
        private int _selected;
        private float _fade;
        private bool _loaded;

        /// <summary>Loads a scene (tests replace it).</summary>
        public Action<string> LoadScene { get; set; } = SceneManager.LoadScene;
        /// <summary>Closes the game (tests replace it).</summary>
        public Action QuitGame { get; set; } = Quit;
        /// <summary>The host the pages run in (null before <see cref="Open"/>).</summary>
        public MenuHost Host => _host;
        /// <summary>Row the cursor is on (0 Begin, 1 Settings, 2 Credits, 3 Quit).</summary>
        public int Selected => _selected;
        /// <summary>True from the moment the game is starting (the fade, then the load).</summary>
        public bool IsStarting { get; private set; }
        /// <summary>Darkness of the fade, 0..1.</summary>
        public float Darkness => _fade;
        /// <inheritdoc />
        public bool PlaysMenuSounds => !IsStarting;

        private void Start()
        {
            ScreenFader.Create(transform, FADE_ORDER).AddSource(() => _fade);
            Open(GameSettings.Shared, gameObject.AddComponent<DspGameClock>());
        }

        /// <summary>Shows the menu (Start; tests call it directly).</summary>
        public void Open(GameSettings settings, DspGameClock clock)
        {
            _settings = settings;
            _clock = clock;
            _host = MenuHost.Create(transform);
            _host.Open(this);
        }

        /// <inheritdoc />
        public void Enter(MenuHost host) => Redraw();

        /// <inheritdoc />
        public void Move(int x, int y)
        {
            if (y == 0 || IsStarting) return;
            _selected = (_selected + Math.Sign(y) + Items.Length) % Items.Length;
            Redraw();
        }

        /// <inheritdoc />
        public void Confirm()
        {
            if (IsStarting) return;
            switch (_selected)
            {
                case 0:
                    if (_settings.Calibrated) StartGame();
                    else _host.Push(new CalibrationPage(_settings, _clock, _ => StartGame()));
                    break;
                case 1:
                    _host.Push(new SettingsPage(_settings, () => new CalibrationPage(_settings, _clock)));
                    break;
                case 2:
                    _host.Push(new CreditsPage(credits));
                    break;
                default:
                    QuitGame();
                    break;
            }
        }

        /// <summary>Esc does nothing here.</summary>
        public void Back() { }

        /// <inheritdoc />
        public void Tick(float unscaledDeltaTime)
        {
            if (!IsStarting || _loaded) return;
            _fade = Mathf.Min(1f, _fade + unscaledDeltaTime / beginFadeSeconds);
            if (_fade < 1f) return;
            _loaded = true;
            LoadScene(gameScene);
        }

        /// <inheritdoc />
        public void Exit() { }

        private void StartGame() => IsStarting = true;

        private void Redraw()
        {
            var lines = new List<MenuLine>(Items.Length);
            for (int i = 0; i < Items.Length; i++) lines.Add(new MenuLine(Items[i], null, i == _selected));
            _host.Screen.Show("SIGHTLESS", null, lines, "W/S choose    E confirm", MenuStyle.MainMenu);
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
