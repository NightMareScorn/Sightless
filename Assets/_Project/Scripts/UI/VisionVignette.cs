using UnityEngine;
using UnityEngine.UI;

namespace Sightless.UI
{
    /// <summary>
    /// The Disciple's narrow sight (LD-02 spec G): the screen darkens toward its edges, always the same, whatever happens in
    /// the fight. An ellipse of the screen's proportions stays clear (<c>clearRadius</c>, in half screens), then darkens with
    /// a smoothstep to <c>edgeAlpha</c> in the corners. Drawn by a shader (no texture) on a <see cref="RawImage"/> that fills a
    /// canvas under the HUD, the dialogue, the Shrine menu and the screen fade; the shader also breaks the rings such a dark
    /// gradient shows in 8-bit colour.
    /// </summary>
    [RequireComponent(typeof(RawImage))]
    [DisallowMultipleComponent]
    public sealed class VisionVignette : MonoBehaviour
    {
        private static readonly float CORNER = Mathf.Sqrt(2f);
        private static readonly int COLOR = Shader.PropertyToID("_Color");
        private static readonly int CLEAR_RADIUS = Shader.PropertyToID("_ClearRadius");
        private static readonly int EDGE_ALPHA = Shader.PropertyToID("_EdgeAlpha");

        [Tooltip("Clear inside this ellipse, in half screens (1 = the middle of an edge, 1.41 = a corner).")]
        [SerializeField, Range(0f, 1.4f)] private float clearRadius = 0.45f;
        [Tooltip("How dark the corners look, 0..1.")]
        [SerializeField, Range(0f, 1f)] private float edgeAlpha = 0.8f;
        [Tooltip("Sightless/UI/Vision Vignette. Referenced here so that a build includes it.")]
        [SerializeField] private Shader shader;

        private Material _material;

        /// <summary>Clear radius (half screens).</summary>
        public float ClearRadius => clearRadius;
        /// <summary>Darkness of the corners.</summary>
        public float EdgeAlpha => edgeAlpha;

        private void OnEnable() => Rebuild();

        private void OnDisable()
        {
            if (_material == null) return;
            GetComponent<RawImage>().material = null;
            if (Application.isPlaying) Destroy(_material);
            else DestroyImmediate(_material);
            _material = null;
        }

        private void OnValidate()
        {
            if (_material != null) Rebuild(); // live tuning
        }

        /// <summary>
        /// Darkness at a point of the screen, (0, 0) the centre and (±1, ±1) the corners: 0 inside
        /// <paramref name="clear"/>, then a smoothstep up to <paramref name="edge"/> in the corners. The shader does the same.
        /// </summary>
        public static float DarknessAt(float x, float y, float clear, float edge)
        {
            float t = Mathf.Clamp01((Mathf.Sqrt(x * x + y * y) - clear) / Mathf.Max(1e-4f, CORNER - clear));
            return edge * t * t * (3f - 2f * t);
        }

        /// <summary>Gives the shader the two values again. Without a shader the image is off, never a white screen.</summary>
        public void Rebuild()
        {
            var image = GetComponent<RawImage>();
            image.raycastTarget = false;
            image.enabled = shader != null;
            if (shader == null) return;
            if (_material == null)
                _material = new Material(shader)
                {
                    name = "Vision vignette (made at run time)",
                    hideFlags = HideFlags.HideAndDontSave,
                };
            _material.SetColor(COLOR, HudPalette.Void);
            _material.SetFloat(CLEAR_RADIUS, clearRadius);
            _material.SetFloat(EDGE_ALPHA, edgeAlpha);
            image.material = _material;
        }
    }
}
