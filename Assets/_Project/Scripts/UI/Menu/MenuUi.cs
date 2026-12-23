using UnityEngine;
using UnityEngine.UI;

namespace Sightless.UI.Menu
{
    /// <summary>
    /// Builds the parts every full-screen menu page is made of (DEV-11, DEV-17): a Screen Space Overlay canvas laid out for
    /// 640 × 360 and scaled by a whole number (<see cref="PixelCanvasScaler"/>), a panel that fills it, and centred-anchor texts.
    /// </summary>
    public static class MenuUi
    {
        /// <summary>Text size of the menus.</summary>
        public const int FONT_SIZE = 10;
        /// <summary>Height of a line of a menu.</summary>
        public const float LINE_HEIGHT = 16f;

        /// <summary>Turns <paramref name="go"/> into the canvas.</summary>
        public static Canvas AddCanvas(GameObject go, int sortingOrder)
        {
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            go.AddComponent<PixelCanvasScaler>();
            return canvas;
        }

        /// <summary>An image over the whole canvas.</summary>
        public static Image AddPanel(Transform canvas, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary><see cref="HudPalette.Void"/> at <paramref name="alpha"/>: the dark behind a page.</summary>
        public static Color Overlay(float alpha)
        {
            Color c = HudPalette.Void;
            c.a = alpha;
            return c;
        }

        /// <summary>A text at (<paramref name="x"/>, <paramref name="y"/>) from the centre of <paramref name="parent"/>.</summary>
        public static Text AddText(Transform parent, string name, float x, float y, float width, float height, TextAnchor anchor, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(width, height);
            r.anchoredPosition = new Vector2(x, y);
            var t = go.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = FONT_SIZE;
            t.alignment = anchor;
            t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }
    }
}
