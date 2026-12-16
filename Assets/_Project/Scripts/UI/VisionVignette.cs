using UnityEngine;
using UnityEngine.UI;

namespace Sightless.UI
{
    /// <summary>
    /// The Disciple's narrow sight (LD-02 spec G): the screen darkens toward its edges, always the same, whatever happens in
    /// the fight. An ellipse of the screen's proportions stays clear (<c>clearRadius</c>, in half screens), then darkens with
    /// a smoothstep to <c>edgeAlpha</c> in the corners. The texture is made at run time on a <see cref="RawImage"/> that fills a
    /// canvas under the HUD, the dialogue, the Shrine menu and the screen fade.
    /// </summary>
    [RequireComponent(typeof(RawImage))]
    [DisallowMultipleComponent]
    public sealed class VisionVignette : MonoBehaviour
    {
        private const int WIDTH = 320, HEIGHT = 180; // a quarter of 1280 × 720; the gradient is smooth
        private static readonly float CORNER = Mathf.Sqrt(2f);

        [Tooltip("Clear inside this ellipse, in half screens (1 = the middle of an edge, 1.41 = a corner).")]
        [SerializeField, Range(0f, 1.4f)] private float clearRadius = 0.55f;
        [Tooltip("How dark the corners look, 0..1.")]
        [SerializeField, Range(0f, 1f)] private float edgeAlpha = 0.6f;

        private Texture2D _texture;

        /// <summary>Clear radius (half screens).</summary>
        public float ClearRadius => clearRadius;
        /// <summary>Darkness of the corners.</summary>
        public float EdgeAlpha => edgeAlpha;

        private void OnEnable() => Rebuild();

        private void OnDisable()
        {
            if (_texture == null) return;
            GetComponent<RawImage>().texture = null;
            if (Application.isPlaying) Destroy(_texture);
            else DestroyImmediate(_texture);
            _texture = null;
        }

        private void OnValidate()
        {
            if (_texture != null) Rebuild(); // live tuning
        }

        /// <summary>
        /// Darkness at a point of the screen, (0, 0) the centre and (±1, ±1) the corners: 0 inside
        /// <paramref name="clear"/>, then a smoothstep up to <paramref name="edge"/> in the corners.
        /// </summary>
        public static float DarknessAt(float x, float y, float clear, float edge)
        {
            float t = Mathf.Clamp01((Mathf.Sqrt(x * x + y * y) - clear) / Mathf.Max(1e-4f, CORNER - clear));
            return edge * t * t * (3f - 2f * t);
        }

        /// <summary>Draws the texture again from the two values.</summary>
        public void Rebuild()
        {
            if (_texture == null)
                _texture = new Texture2D(WIDTH, HEIGHT, TextureFormat.RGBA32, false)
                {
                    name = "Vision vignette (made at run time)",
                    hideFlags = HideFlags.HideAndDontSave,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                };
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            var pixels = new Color32[WIDTH * HEIGHT];
            Color32 c = HudPalette.Void;
            for (int py = 0; py < HEIGHT; py++)
            for (int px = 0; px < WIDTH; px++)
            {
                float d = DarknessAt((px + 0.5f) / WIDTH * 2f - 1f, (py + 0.5f) / HEIGHT * 2f - 1f, clearRadius, edgeAlpha);
                c.a = (byte)Mathf.RoundToInt(ScreenFader.AlphaFor(d, linear) * 255f);
                pixels[py * WIDTH + px] = c;
            }
            _texture.SetPixels32(pixels);
            _texture.Apply(false);
            var image = GetComponent<RawImage>();
            image.texture = _texture;
            image.color = Color.white;
            image.raycastTarget = false;
        }
    }
}
