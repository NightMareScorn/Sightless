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

        private const float LINE_HEIGHT = 16f;
        private const float COLUMN_WIDTH = 190f;
        private const int FONT_SIZE = 10;

        private GameObject _root;
        private Text _title, _body, _hint;
        private readonly List<Text> _labels = new List<Text>();
        private readonly List<Text> _values = new List<Text>();
        private Font _font;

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
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            gameObject.AddComponent<PixelCanvasScaler>();

            _root = new GameObject("Menu panel", typeof(RectTransform));
            _root.transform.SetParent(transform, false);
            var rect = (RectTransform)_root.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var bg = _root.AddComponent<Image>();
            bg.color = new Color(HudPalette.Void.r / 255f, HudPalette.Void.g / 255f, HudPalette.Void.b / 255f, 0.9f);
            bg.raycastTarget = false;

            _title = MakeText("Title", 0f, 140f, 460f, 20f, TextAnchor.MiddleCenter, HudPalette.Gold);
            _body = MakeText("Body", 0f, 70f, 460f, 100f, TextAnchor.UpperCenter, HudPalette.White);
            _hint = MakeText("Hint", 0f, -150f, 560f, 20f, TextAnchor.MiddleCenter, HudPalette.MistGrey);
            _root.SetActive(false);
        }

        private Text MakeText(string name, float x, float y, float width, float height, TextAnchor anchor, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(_root.transform, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(width, height);
            r.anchoredPosition = new Vector2(x, y);
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.fontSize = FONT_SIZE;
            t.alignment = anchor;
            t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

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
        /// </summary>
        public void Show(string title, string body, IReadOnlyList<MenuLine> lines, string hint)
        {
            if (_root == null) return;
            _root.SetActive(true);
            _title.text = title ?? string.Empty;
            _body.text = body ?? string.Empty;
            _hint.text = hint ?? string.Empty;
            bool hasBody = !string.IsNullOrEmpty(body);
            int n = Mathf.Min(lines != null ? lines.Count : 0, MAX_LINES);
            EnsureLines(n);
            float top = hasBody ? 10f : 108f;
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
