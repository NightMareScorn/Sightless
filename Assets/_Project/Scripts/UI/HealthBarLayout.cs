using System;
using UnityEngine;

namespace Sightless.UI
{
    /// <summary>What the health bar shows in one frame, in whole pixels of the 640 × 360 HUD.</summary>
    public readonly struct HealthBarFrame
    {
        /// <summary>Width of the health part (Bamboo, or Danger when low).</summary>
        public readonly int HealthPx;
        /// <summary>Width of the recoverable (orange) part right after it (DEV-24; 0 for now).</summary>
        public readonly int OrangePx;
        /// <summary>True at or under the low-health threshold: the health part turns Danger (art bible §7).</summary>
        public readonly bool Low;

        /// <summary>Creates a frame.</summary>
        public HealthBarFrame(int healthPx, int orangePx, bool low)
        {
            HealthPx = healthPx;
            OrangePx = orangePx;
            Low = low;
        }
    }

    /// <summary>
    /// The health bar of the HUD as plain math (GDD 2.6; art bible §4, §7; DEV-08 spec C): the bar is
    /// <c>widthPx</c> pixels for the maximum health, split in <c>segments</c> (5 × 20) by thin marks; the health part is
    /// as wide as the health, the orange part (DEV-24) follows it; at or under the low threshold the health part is
    /// Danger, never blinking.
    /// </summary>
    public static class HealthBarLayout
    {
        /// <summary>Computes one frame.</summary>
        public static HealthBarFrame Compute(int current, int orange, int max, int widthPx, float lowFraction)
        {
            if (max <= 0 || widthPx <= 0) return new HealthBarFrame(0, 0, false);
            int health = Mathf.Clamp(Mathf.FloorToInt((float)Math.Max(0, current) / max * widthPx + 1e-4f), 0, widthPx); // never shows more than there is
            int orangePx = Mathf.Clamp(Mathf.FloorToInt((float)Math.Max(0, orange) / max * widthPx + 1e-4f), 0, widthPx - health);
            bool low = current > 0 && current <= lowFraction * max + 1e-4f;
            return new HealthBarFrame(health, orangePx, low);
        }

        /// <summary>X (pixels from the bar's left) of the mark between segment <paramref name="index"/> − 1 and <paramref name="index"/>.</summary>
        public static int MarkX(int index, int segments, int widthPx) =>
            segments <= 0 ? 0 : Mathf.RoundToInt((float)widthPx * index / segments);

        /// <summary>
        /// Whole-number HUD scale for a screen (art bible §7: text and icons scale by integers only): the largest n with
        /// 640·n × 360·n fitting the screen, at least 1.
        /// </summary>
        public static int PixelScale(int screenWidth, int screenHeight, int referenceWidth = 640, int referenceHeight = 360) =>
            Math.Max(1, Math.Min(screenWidth / Math.Max(1, referenceWidth), screenHeight / Math.Max(1, referenceHeight)));
    }
}
