using System;

namespace Sightless.Settings
{
    /// <summary>Typing speed choices of the Settings page (characters per second).</summary>
    public enum TextSpeed
    {
        /// <summary>25 characters per second.</summary>
        Slow,
        /// <summary>40 characters per second (the GDD 3.6 speed).</summary>
        Normal,
        /// <summary>70 characters per second.</summary>
        Fast,
    }

    /// <summary>
    /// Everything the player can set (DEV-11): five volume bars, screen shake, text speed, swapped channels, the audio offset
    /// from calibration and whether calibration was done. Plain data with the stepping rules of the Settings page; saved
    /// by <see cref="SettingsStore"/>.
    /// </summary>
    public sealed class SettingsData
    {
        /// <summary>Volume bar step (percent).</summary>
        public const int VOLUME_STEP = 10;
        /// <summary>Lowest audio offset calibration may store (ms).</summary>
        public const int MIN_OFFSET_MS = -50;
        /// <summary>Highest audio offset calibration may store (ms).</summary>
        public const int MAX_OFFSET_MS = 250;

        private static readonly int[] ShakeChoices = { 0, 50, 100 };

        private readonly int[] _volume = { 100, 100, 100, 100, 100 };
        private int _shake = 100;
        private int _offsetMs;

        /// <summary>Text speed.</summary>
        public TextSpeed TextSpeed { get; set; } = TextSpeed.Normal;
        /// <summary>True when left and right are swapped.</summary>
        public bool SwapChannels { get; set; }
        /// <summary>True once the calibration was done or skipped.</summary>
        public bool Calibrated { get; set; }

        /// <summary>Volume bar of <paramref name="group"/>, 0..100 in steps of 10.</summary>
        public int Volume(VolumeGroup group) => _volume[(int)group];

        /// <summary>Sets a volume bar, snapped to the step and clamped to 0..100.</summary>
        public void SetVolume(VolumeGroup group, int percent) => _volume[(int)group] = SnapVolume(percent);

        /// <summary>Screen shake percent: 0, 50 or 100.</summary>
        public int ShakePercent
        {
            get => _shake;
            set => _shake = NearestShake(value);
        }

        /// <summary>Audio offset in ms, clamped to the calibration range.</summary>
        public int AudioOffsetMs
        {
            get => _offsetMs;
            set => _offsetMs = Math.Max(MIN_OFFSET_MS, Math.Min(MAX_OFFSET_MS, value));
        }

        /// <summary>Audio offset in seconds, as the resolver takes it.</summary>
        public double AudioOffsetSeconds => _offsetMs / 1000.0;

        /// <summary>Characters per second of <paramref name="speed"/>.</summary>
        public static float CharactersPerSecond(TextSpeed speed)
        {
            switch (speed)
            {
                case TextSpeed.Slow: return 25f;
                case TextSpeed.Fast: return 70f;
                default: return 40f;
            }
        }

        /// <summary>Characters per second now.</summary>
        public float CharactersPerSecond() => CharactersPerSecond(TextSpeed);

        /// <summary>A volume snapped to the nearest step, 0..100.</summary>
        public static int SnapVolume(int percent)
        {
            int clamped = Math.Max(0, Math.Min(100, percent));
            return (int)Math.Round(clamped / (double)VOLUME_STEP) * VOLUME_STEP;
        }

        /// <summary>The shake choice nearest to <paramref name="percent"/>.</summary>
        public static int NearestShake(int percent)
        {
            int best = ShakeChoices[0];
            foreach (int c in ShakeChoices)
                if (Math.Abs(c - percent) < Math.Abs(best - percent)) best = c;
            return best;
        }

        /// <summary>The next (+1) or previous (−1) shake choice; stops at the ends.</summary>
        public static int StepShake(int current, int direction)
        {
            int i = Array.IndexOf(ShakeChoices, NearestShake(current)) + Math.Sign(direction);
            return ShakeChoices[Math.Max(0, Math.Min(ShakeChoices.Length - 1, i))];
        }

        /// <summary>The next (+1) or previous (−1) text speed; stops at the ends.</summary>
        public static TextSpeed StepTextSpeed(TextSpeed current, int direction)
        {
            int i = (int)current + Math.Sign(direction);
            return (TextSpeed)Math.Max(0, Math.Min(2, i));
        }

        /// <summary>Copies every value of <paramref name="other"/> into this.</summary>
        public void CopyFrom(SettingsData other)
        {
            Array.Copy(other._volume, _volume, _volume.Length);
            _shake = other._shake;
            _offsetMs = other._offsetMs;
            TextSpeed = other.TextSpeed;
            SwapChannels = other.SwapChannels;
            Calibrated = other.Calibrated;
        }
    }
}
