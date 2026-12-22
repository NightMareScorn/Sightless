using System;
using Sightless.Settings;
using Sightless.UI.Menu;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Sightless.UI
{
    /// <summary>
    /// The ending (DEV-17), the one component of the Ending scene: white lines on black that appear one under another
    /// (<see cref="EndingTimeline"/>), the flute with one of them, then the credits; closing the credits loads the main menu.
    /// E / Enter / Space shows the next line now, and after the last one opens the credits. It is the first page of its own
    /// <see cref="MenuHost"/>, which gives it the menu keys.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EndingScreen : MonoBehaviour, IMenuPage, IMenuSoundControl
    {
        private const int TEXT_ORDER = 500;
        private const int FADE_ORDER = 600;
        private const float LINE_SPACING = 24f;
        private const float WIDTH = 560f;
        private const float MAX_STEP = 0.1f; // the long first frame after a scene load must not eat the first line

        [Header("Text")]
        [SerializeField] private string[] lines =
        {
            "The Gatekeeper has fallen.",
            "One student still listens.",
            "Far away, the flute plays again.",
        };
        [Tooltip("When each line appears, s from the start of the scene.")]
        [SerializeField] private float[] lineTimes = { 1f, 3.5f, 6f };
        [SerializeField, Min(0f)] private float lineFadeSeconds = 0.6f;

        [Header("Flute")]
        [SerializeField] private AudioClip flute;
        [Tooltip("Index of the line the flute plays with.")]
        [SerializeField, Min(0)] private int fluteLine = 2;

        [Header("End")]
        [Tooltip("Everything fades out from here to Credits At, s.")]
        [SerializeField, Min(0f)] private float fadeOutStart = 12f;
        [SerializeField, Min(0f)] private float creditsAt = 13f;
        [Tooltip("Keys do nothing for this long, s.")]
        [SerializeField, Min(0f)] private float inputDelay = 1f;
        [SerializeField] private TextAsset credits;
        [Tooltip("Scene loaded when the credits close (it is in the build settings).")]
        [SerializeField] private string menuScene = MainMenuScreen.SCENE;

        private EndingTimeline _timeline;
        private MenuHost _host;
        private GameObject _view;
        private Text[] _texts;
        private AudioSource _source;
        private bool _leaving;

        /// <summary>Loads a scene (tests replace it).</summary>
        public Action<string> LoadScene { get; set; } = SceneManager.LoadScene;
        /// <summary>The host the pages run in (null before <see cref="Open"/>).</summary>
        public MenuHost Host => _host;
        /// <summary>The order of things.</summary>
        public EndingTimeline Timeline => _timeline;
        /// <summary>The lines.</summary>
        public string[] Lines => lines;
        /// <summary>True once the flute was started.</summary>
        public bool FluteStarted { get; private set; }
        /// <summary>No cursor here: the menu sounds stay quiet.</summary>
        public bool PlaysMenuSounds => false;

        private void Start() => Open();

        private void OnEnable() => Cursor.visible = false; // it would sit in the middle of the text

        private void OnDisable() => Cursor.visible = true;

        /// <summary>Starts the ending (Start; tests call it directly).</summary>
        public void Open()
        {
            int count = Mathf.Min(lines.Length, lineTimes.Length);
            var times = new float[count];
            Array.Copy(lineTimes, times, count);
            _timeline = new EndingTimeline(times, lineFadeSeconds, fadeOutStart, creditsAt, inputDelay);

            _view = new GameObject("Ending canvas");
            _view.transform.SetParent(transform, false);
            MenuUi.AddCanvas(_view, TEXT_ORDER);
            _texts = new Text[count];
            for (int i = 0; i < count; i++)
            {
                _texts[i] = MenuUi.AddText(_view.transform, $"Line {i}", 0f, ((count - 1) * 0.5f - i) * LINE_SPACING, WIDTH,
                    LINE_SPACING, TextAnchor.MiddleCenter, HudPalette.White);
                _texts[i].text = lines[i];
            }
            ScreenFader.Create(_view.transform, FADE_ORDER).AddSource(() => _timeline.Darkness);

            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            _source.outputAudioMixerGroup = AudioRoutes.Effects; // as in the Prologue
            _source.clip = flute;
            if (flute != null) flute.LoadAudioData();

            Draw();
            _host = MenuHost.Create(transform);
            _host.Closed += Leave;
            _host.Open(this);
        }

        /// <inheritdoc />
        public void Enter(MenuHost host) { }

        /// <inheritdoc />
        public void Move(int x, int y) { }

        /// <inheritdoc />
        public void Confirm()
        {
            _timeline.Next();
            Apply();
        }

        /// <summary>Esc does nothing here.</summary>
        public void Back() { }

        /// <inheritdoc />
        public void Tick(float unscaledDeltaTime)
        {
            _timeline.Advance(Mathf.Min(unscaledDeltaTime, MAX_STEP));
            Apply();
        }

        /// <inheritdoc />
        public void Exit() => _view.SetActive(false);

        private void Apply()
        {
            Draw();
            if (!FluteStarted && _timeline.ShownLines > fluteLine)
            {
                FluteStarted = true;
                if (flute != null) _source.Play();
            }
            if (_timeline.IsOver) _host.Replace(new CreditsPage(credits)); // the flute, when skipped to, plays on
        }

        private void Draw()
        {
            for (int i = 0; i < _texts.Length; i++)
            {
                Color c = HudPalette.White;
                c.a = _timeline.LineAlpha(i);
                _texts[i].color = c;
            }
        }

        private void Leave()
        {
            if (_leaving) return;
            _leaving = true;
            LoadScene(menuScene);
        }
    }
}
