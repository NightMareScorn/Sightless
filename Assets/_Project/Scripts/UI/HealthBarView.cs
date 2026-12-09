using Sightless.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Sightless.UI
{
    /// <summary>
    /// The HUD health bar (GDD 2.6; art bible §7; DEV-08 spec C): Bamboo for health on a Shadow background, split in 5 by
    /// marks, Danger at or under 20% (no blink), and the orange layer of DEV-24 already in place (always 0 wide for now).
    /// Drawn from the real health every frame, so a Tea heal rises smoothly with it.
    /// </summary>
    public sealed class HealthBarView : MonoBehaviour
    {
        [SerializeField] private PlayerHealth health;
        [Tooltip("The health part: anchored left, its width is set in pixels.")]
        [SerializeField] private Image fill;
        [Tooltip("The orange (recoverable) part, after the health part (DEV-24).")]
        [SerializeField] private Image orange;
        [Tooltip("Bar width in 640 × 360 pixels for the maximum health.")]
        [SerializeField, Min(1)] private int widthPx = 100;
        [SerializeField] private Color normalColor = HudPalette.Bamboo;
        [SerializeField] private Color lowColor = HudPalette.Danger;

        /// <summary>The frame drawn last (diagnostics, tests).</summary>
        public HealthBarFrame Last { get; private set; }

        private void LateUpdate()
        {
            if (health == null || health.Model == null) return;
            PlayerHealthModel m = health.Model;
            Last = HealthBarLayout.Compute(m.Current, m.Orange, m.Max, widthPx, health.LowHealthFraction);
            if (fill != null)
            {
                SetWidth(fill.rectTransform, Last.HealthPx, 0);
                fill.color = Last.Low ? lowColor : normalColor;
            }
            if (orange != null) SetWidth(orange.rectTransform, Last.OrangePx, Last.HealthPx);
        }

        private static void SetWidth(RectTransform r, int width, int x)
        {
            r.anchoredPosition = new Vector2(x, r.anchoredPosition.y);
            r.sizeDelta = new Vector2(width, r.sizeDelta.y);
        }
    }
}
