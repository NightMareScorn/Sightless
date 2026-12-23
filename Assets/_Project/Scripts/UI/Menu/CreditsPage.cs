using UnityEngine;
using UnityEngine.UI;

namespace Sightless.UI.Menu
{
    /// <summary>
    /// The credits (DEV-17), opened by the main menu and by the ending: a <see cref="CreditsRoll"/> of a text file on its own
    /// canvas. E / Enter / Space / Esc closes the page, and it closes by itself at the end.
    /// </summary>
    public sealed class CreditsPage : IMenuPage, IMenuSoundControl
    {
        private const int SORTING_ORDER = 500;
        private const float OVERLAY_ALPHA = 0.9f;
        private const float WIDTH = 460f;

        private readonly TextAsset _file;
        private MenuHost _host;
        private GameObject _view;
        private Canvas _canvas;
        private RectTransform _rows;

        /// <summary>Creates the page over <paramref name="file"/>.</summary>
        public CreditsPage(TextAsset file) => _file = file;

        /// <summary>The roll (valid while the page is open).</summary>
        public CreditsRoll Roll { get; private set; }

        /// <summary>No cursor here: the menu sounds stay quiet.</summary>
        public bool PlaysMenuSounds => false;

        /// <inheritdoc />
        public void Enter(MenuHost host)
        {
            _host = host;
            host.Screen.Hide();
            // A window that is no multiple of 360 high shows more than 360 px: start under its real edge.
            float scale = HealthBarLayout.PixelScale(Screen.width, Screen.height);
            Roll = new CreditsRoll(_file != null ? _file.text : null, Mathf.Max(180f, Screen.height / scale * 0.5f));

            _view = new GameObject("Credits canvas");
            _view.transform.SetParent(host.transform, false);
            _canvas = MenuUi.AddCanvas(_view, SORTING_ORDER);
            Image panel = MenuUi.AddPanel(_view.transform, "Credits panel", MenuUi.Overlay(OVERLAY_ALPHA));
            _rows = (RectTransform)new GameObject("Rows", typeof(RectTransform)).transform;
            _rows.SetParent(panel.transform, false);
            for (int i = 0; i < Roll.Lines.Count; i++)
            {
                CreditsLine line = Roll.Lines[i];
                Text t = MenuUi.AddText(_rows, $"Credit {i}", 0f, -i * MenuUi.LINE_HEIGHT, WIDTH, MenuUi.LINE_HEIGHT,
                    TextAnchor.MiddleCenter, line.IsHeading ? HudPalette.Gold : HudPalette.White);
                t.horizontalOverflow = HorizontalWrapMode.Overflow; // a long line must not wrap onto the next one
                t.text = line.Text;
            }
            Place();
        }

        /// <inheritdoc />
        public void Move(int x, int y) { }

        /// <inheritdoc />
        public void Confirm() => _host.Pop();

        /// <inheritdoc />
        public void Back() => _host.Pop();

        /// <inheritdoc />
        public void Tick(float unscaledDeltaTime)
        {
            Roll.Advance(unscaledDeltaTime);
            if (Roll.IsDone) _host.Pop();
            else Place();
        }

        /// <inheritdoc />
        public void Exit()
        {
            if (_view == null) return;
            if (Application.isPlaying) Object.Destroy(_view);
            else Object.DestroyImmediate(_view);
            _view = null;
        }

        // On whole screen pixels: finer than layout pixels, so the roll is smooth, and the letters do not shimmer.
        private void Place()
        {
            float scale = Mathf.Max(1f, _canvas.scaleFactor);
            _rows.anchoredPosition = new Vector2(0f, Mathf.Round(Roll.LineY(0) * scale) / scale);
        }
    }
}
