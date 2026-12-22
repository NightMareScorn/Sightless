using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Sightless.UI.Menu
{
    /// <summary>One line of a menu: a label (left, or centred when there is no value), an optional value (right), and how it is drawn.</summary>
    public readonly struct MenuLine
    {
        /// <summary>Label (left column).</summary>
        public readonly string Label;
        /// <summary>Value (right column), or null for a centred label.</summary>
        public readonly string Value;
        /// <summary>The line the cursor is on.</summary>
        public readonly bool Selected;
        /// <summary>Drawn in Mist grey (information, not a choice).</summary>
        public readonly bool Dim;

        /// <summary>Creates a line.</summary>
        public MenuLine(string label, string value = null, bool selected = false, bool dim = false)
        {
            Label = label;
            Value = value;
            Selected = selected;
            Dim = dim;
        }
    }

    /// <summary>Where a page puts its title and rows, and how dark it makes what is behind it (DEV-17).</summary>
    public sealed class MenuStyle
    {
        /// <summary>The pause list, Settings, the calibration: small title at the top, nearly black.</summary>
        public static readonly MenuStyle Page = new MenuStyle(MenuUi.FONT_SIZE, 140f, 108f, 0.9f);
        /// <summary>The main menu: big title, rows under the middle, the background shows through.</summary>
        public static readonly MenuStyle MainMenu = new MenuStyle(40, 80f, -20f, 0.55f);

        /// <summary>Font size of the title.</summary>
        public readonly int TitleSize;
        /// <summary>Height of the title from the middle of the screen.</summary>
        public readonly float TitleY;
        /// <summary>Height of the first row (of a page without a body).</summary>
        public readonly float FirstRowY;
        /// <summary>Alpha of the dark overlay.</summary>
        public readonly float OverlayAlpha;

        private MenuStyle(int titleSize, float titleY, float firstRowY, float overlayAlpha)
        {
            TitleSize = titleSize;
            TitleY = titleY;
            FirstRowY = firstRowY;
            OverlayAlpha = overlayAlpha;
        }
    }

    /// <summary>
    /// The one canvas the pause menu, the Settings page and the calibration are drawn on (DEV-11): a Screen Space Overlay canvas
    /// laid out for 640 × 360 and scaled by a whole number (<see cref="PixelCanvasScaler"/>), in the HUD palette
    /// (<see cref="HudPalette"/>), built in code so it exists in every scene. Draws a title, a paragraph, up to
    /// <see cref="MAX_LINES"/> lines and a hint; the pages decide what goes in them.
    /// </summary>
    public sealed class MenuScreen : MonoBehaviour
    {
        /// <summary>Most lines a page may show.</summary>
        public const int MAX_LINES = 14;

        private const float LINE_HEIGHT = MenuUi.LINE_HEIGHT;
        private const float COLUMN_WIDTH = 190f;

        private GameObject _root;
        private Image _overlay;
        private Text _title, _body, _hint;
        private readonly List<Text> _labels = new List<Text>();
        private readonly List<Text> _values = new List<Text>();

        /// <summary>True while the screen is up.</summary>
        public bool IsVisible => _root != null && _root.activeSelf;

        /// <summary>Makes a screen on a new GameObject (child of <paramref name="parent"/> when given).</summary>
        public static MenuScreen Create(Transform parent = null, int sortingOrder = 500)
        {
            var go = new GameObject("Menu canvas");
            if (parent != null) go.transform.SetParent(parent, false);
            var screen = go.AddComponent<MenuScreen>();
            screen.Build(sortingOrder);
            return screen;
        }

        private void Build(int sortingOrder)
        {
            MenuUi.AddCanvas(gameObject, sortingOrder);
            _overlay = MenuUi.AddPanel(transform, "Menu panel", MenuUi.Overlay(MenuStyle.Page.OverlayAlpha));
            _root = _overlay.gameObject;

            _title = MakeText("Title", 0f, 140f, 460f, 20f, TextAnchor.MiddleCenter, HudPalette.Gold);
            _body = MakeText("Body", 0f, 70f, 460f, 100f, TextAnchor.UpperCenter, HudPalette.White);
            _hint = MakeText("Hint", 0f, -150f, 560f, 20f, TextAnchor.MiddleCenter, HudPalette.MistGrey);
            _root.SetActive(false);
        }

        private Text MakeText(string name, float x, float y, float width, float height, TextAnchor anchor, Color color) =>
            MenuUi.AddText(_root.transform, name, x, y, width, height, anchor, color);

        private void EnsureLines(int count)
        {
            while (_labels.Count < count)
            {
                int i = _labels.Count;
                _labels.Add(MakeText($"Line {i}", 0f, 0f, COLUMN_WIDTH, LINE_HEIGHT, TextAnchor.MiddleLeft, HudPalette.White));
                _values.Add(MakeText($"Value {i}", 0f, 0f, COLUMN_WIDTH, LINE_HEIGHT, TextAnchor.MiddleRight, HudPalette.White));
            }
        }

        /// <summary>
        /// Draws a page: <paramref name="title"/> on top, the paragraph <paramref name="body"/> under it (may be empty), then the
        /// <paramref name="lines"/> (the cursor on the one that is selected) and <paramref name="hint"/> at the bottom.
        /// <paramref name="style"/> null = <see cref="MenuStyle.Page"/>.
        /// </summary>
        public void Show(string title, string body, IReadOnlyList<MenuLine> lines, string hint, MenuStyle style = null)
        {
            if (_root == null) return;
            _root.SetActive(true);
            style ??= MenuStyle.Page;
            _overlay.color = MenuUi.Overlay(style.OverlayAlpha);
            _title.fontSize = style.TitleSize;
            ((RectTransform)_title.transform).anchoredPosition = new Vector2(0f, style.TitleY);
            _title.text = title ?? string.Empty;
            _body.text = body ?? string.Empty;
            _hint.text = hint ?? string.Empty;
            bool hasBody = !string.IsNullOrEmpty(body);
            int n = Mathf.Min(lines != null ? lines.Count : 0, MAX_LINES);
            EnsureLines(n);
            float top = hasBody ? 10f : style.FirstRowY;
            for (int i = 0; i < _labels.Count; i++)
            {
                bool used = i < n;
                _labels[i].enabled = used;
                _values[i].enabled = used;
                if (!used) continue;
                MenuLine line = lines[i];
                Color color = line.Dim ? (Color)HudPalette.MistGrey : line.Selected ? (Color)HudPalette.Gold : (Color)HudPalette.White;
                float y = top - i * LINE_HEIGHT;
                bool centred = line.Value == null;
                var lr = (RectTransform)_labels[i].transform;
                lr.sizeDelta = new Vector2(centred ? 2f * COLUMN_WIDTH : COLUMN_WIDTH, LINE_HEIGHT);
                lr.anchoredPosition = new Vector2(centred ? 0f : -COLUMN_WIDTH * 0.5f, y);
                _labels[i].alignment = centred ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
                _labels[i].text = (line.Selected ? "> " : centred ? string.Empty : "  ") + line.Label;
                _labels[i].color = color;
                var vr = (RectTransform)_values[i].transform;
                vr.anchoredPosition = new Vector2(COLUMN_WIDTH * 0.5f, y);
                _values[i].text = line.Value ?? string.Empty;
                _values[i].color = color;
            }
        }

        /// <summary>Hides the screen.</summary>
        public void Hide()
        {
            if (_root != null) _root.SetActive(false);
        }
    }
}
