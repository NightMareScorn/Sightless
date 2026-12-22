using System;

namespace Sightless.UI
{
    /// <summary>
    /// The boss health bar as plain math (DEV-15 §5): <see cref="WidthPx"/> pixels of the 640 × 360 HUD for the maximum health;
    /// the fill follows the health at once (no easing); shown from the start of the fight, hidden on a reset and during the
    /// death fade. A boss still alive always shows at least one pixel.
    /// </summary>
    public sealed class BossHealthBarModel
    {
        /// <summary>Bar width (px).</summary>
        public const int WidthPx = 200;
        /// <summary>Bar height (px).</summary>
        public const int HeightPx = 4;

        private int _current;

        /// <summary>Creates a hidden, full bar for a boss of <paramref name="max"/> health.</summary>
        public BossHealthBarModel(int max)
        {
            Max = Math.Max(1, max);
            _current = Max;
        }

        /// <summary>Maximum health.</summary>
        public int Max { get; private set; }
        /// <summary>Health now.</summary>
        public int Current => _current;
        /// <summary>True while the bar is on screen.</summary>
        public bool Visible { get; private set; }

        /// <summary>Width of the fill (px): proportional to the health, 1 px at least while the boss lives.</summary>
        public int FillPx
        {
            get
            {
                if (_current <= 0) return 0;
                int px = (int)Math.Floor((double)_current / Max * WidthPx + 1e-6);
                return Math.Max(1, Math.Min(WidthPx, px));
            }
        }

        /// <summary>Sets the health (clamped to 0..max). The fill drops at once.</summary>
        public void SetHealth(int current) => _current = Math.Max(0, Math.Min(Max, current));

        /// <summary>
        /// Sets the health and its maximum. The view reads both from the boss every time, so a bar made before the boss had its
        /// health (the order of Start is not fixed) does not keep a wrong maximum (AUD-06 fix).
        /// </summary>
        public void SetHealth(int current, int max)
        {
            Max = Math.Max(1, max);
            SetHealth(current);
        }

        /// <summary>The fight starts: shown.</summary>
        public void Show() => Visible = true;

        /// <summary>Reset or death fade: hidden.</summary>
        public void Hide() => Visible = false;

        /// <summary>Full health again and hidden (the dream wake).</summary>
        public void Reset()
        {
            _current = Max;
            Visible = false;
        }
    }
}
