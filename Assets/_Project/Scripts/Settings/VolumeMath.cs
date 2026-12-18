using System;

namespace Sightless.Settings
{
    /// <summary>
    /// Slider percent to mixer decibels (DEV-11). A bar at v % multiplies the group's default level by v / 100, so
    /// 100 % is 0 dB (the level the tuning was done at: Text sounds keeps its 20 % base from the dialogue config) and
    /// 0 % is silent.
    /// </summary>
    public static class VolumeMath
    {
        /// <summary>Mixer value of a silent group (dB).</summary>
        public const float SILENT_DB = -80f;

        /// <summary>0 % = <see cref="SILENT_DB"/>, otherwise 20 · log10(percent / 100).</summary>
        public static float PercentToDb(int percent)
        {
            if (percent <= 0) return SILENT_DB;
            return (float)(20.0 * Math.Log10(Math.Min(percent, 100) / 100.0));
        }
    }

    /// <summary>The five mixer groups that have a volume bar, with the exposed parameter of each (see the mixer asset).</summary>
    public enum VolumeGroup
    {
        /// <summary>Everything.</summary>
        Master,
        /// <summary>Music (none yet).</summary>
        Music,
        /// <summary>Fire and other ambience loops.</summary>
        Ambience,
        /// <summary>Dialogue blips.</summary>
        TextSounds,
        /// <summary>Combat tells, feedback, player sounds, world cues.</summary>
        Combat,
    }

    /// <summary>Names of the exposed mixer parameters.</summary>
    public static class MixerParameters
    {
        /// <summary>Exposed volume parameter of <paramref name="group"/>.</summary>
        public static string Of(VolumeGroup group) => group + "Vol";

        /// <summary>
        /// Exposed low-pass cutoff parameters the hit muffle drives (AUD-04, GDD 3.5): every mixer group a hit may muffle.
        /// Tells and the hit sound sit in a group without a low-pass; UI and calibration are on Master, also without one.
        /// </summary>
        public static readonly string[] MuffleCutoffs = { "MusicLowpass", "AmbienceLowpass", "TextSoundsLowpass", "EffectsLowpass" };
    }

    /// <summary>Stereo pan helpers (DEV-11 "swap left/right channels").</summary>
    public static class PanSwap
    {
        /// <summary>The pan to give an AudioSource: <paramref name="pan"/> inverted when the channels are swapped.</summary>
        public static float Apply(float pan, bool swapped) => swapped ? -pan : pan;
    }

    /// <summary>Camera shake scale (DEV-11 "screen shake 0 / 50 / 100 %").</summary>
    public static class ShakeScale
    {
        /// <summary>
        /// A shake offset in whole pixels scaled by <paramref name="percent"/> (0..100): the size is rounded down, the
        /// direction kept. 0 % is no shake at all.
        /// </summary>
        public static int Pixels(int pixels, int percent)
        {
            if (percent <= 0 || pixels == 0) return 0;
            int scaled = (int)Math.Floor(Math.Abs(pixels) * Math.Min(percent, 100) / 100.0 + 1e-9);
            return pixels < 0 ? -scaled : scaled;
        }
    }
}
