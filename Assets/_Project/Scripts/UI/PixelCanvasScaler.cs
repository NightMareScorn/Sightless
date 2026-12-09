using UnityEngine;

namespace Sightless.UI
{
    /// <summary>
    /// Scales a Screen Space Overlay canvas laid out for 640 × 360 (the Pixel Perfect Camera's reference) by a whole number,
    /// so HUD pixels stay square (art bible §7). Overlay HUD is never moved by the camera shake (GDD 2.10).
    /// </summary>
    [RequireComponent(typeof(Canvas))]
    [ExecuteAlways]
    public sealed class PixelCanvasScaler : MonoBehaviour
    {
        [SerializeField, Min(1)] private int referenceWidth = 640;
        [SerializeField, Min(1)] private int referenceHeight = 360;

        private Canvas _canvas;

        private void LateUpdate()
        {
            if (_canvas == null) _canvas = GetComponent<Canvas>();
            _canvas.scaleFactor = HealthBarLayout.PixelScale(Screen.width, Screen.height, referenceWidth, referenceHeight);
        }
    }
}
