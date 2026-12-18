using UnityEngine;

namespace Sightless.Audio
{
    /// <summary>
    /// The low-pass of the hit muffle (GDD 3.5), plain C#: when the player takes a hit that hurts, every sound but the attack
    /// tells and the hit sound is low-passed for <see cref="HitMuffleSettings.TotalSeconds"/>: the cutoff drops to
    /// <see cref="HitMuffleSettings.MuffledHz"/> in <see cref="HitMuffleSettings.DropSeconds"/>, holds, and returns to open
    /// over the last <see cref="HitMuffleSettings.ReleaseSeconds"/>. A new hit restarts the envelope; the drop then starts
    /// from the cutoff at that moment, so there is no jump. Cutoffs move in octaves (geometric), which sounds even.
    /// </summary>
    public sealed class HitMuffleEnvelope
    {
        private double _start = double.NegativeInfinity;
        private float _from;

        /// <summary>Tuning.</summary>
        public HitMuffleSettings Settings;

        /// <summary>Creates an envelope.</summary>
        public HitMuffleEnvelope(HitMuffleSettings settings)
        {
            Settings = settings;
            _from = settings.OpenHz;
        }

        /// <summary>A hit that hurts at <paramref name="now"/> (game clock): starts, or restarts from the current cutoff.</summary>
        public void Trigger(double now)
        {
            _from = CutoffAt(now);
            _start = now;
        }

        /// <summary>Back to open at once (a scene is leaving).</summary>
        public void Clear()
        {
            _start = double.NegativeInfinity;
            _from = Settings.OpenHz;
        }

        /// <summary>True while the envelope still changes the cutoff at <paramref name="now"/>.</summary>
        public bool IsActive(double now) => now >= _start && now < _start + Settings.TotalSeconds;

        /// <summary>Cutoff (Hz) at <paramref name="now"/>.</summary>
        public float CutoffAt(double now)
        {
            double t = now - _start;
            HitMuffleSettings s = Settings;
            if (t < 0.0 || t >= s.TotalSeconds) return s.OpenHz;
            double releaseStart = s.TotalSeconds - s.ReleaseSeconds;
            if (t < s.DropSeconds) return Octaves(_from, s.MuffledHz, s.DropSeconds > 0f ? (float)(t / s.DropSeconds) : 1f);
            if (t < releaseStart) return s.MuffledHz;
            return Octaves(s.MuffledHz, s.OpenHz, s.ReleaseSeconds > 0f ? (float)((t - releaseStart) / s.ReleaseSeconds) : 1f);
        }

        private static float Octaves(float from, float to, float t) => from * Mathf.Pow(to / from, Mathf.Clamp01(t));
    }

    /// <summary>Tuning of <see cref="HitMuffleEnvelope"/>: GDD 3.5 values.</summary>
    public struct HitMuffleSettings
    {
        /// <summary>Whole length (s).</summary>
        public float TotalSeconds;
        /// <summary>Time to fall to <see cref="MuffledHz"/> (s).</summary>
        public float DropSeconds;
        /// <summary>Time to return to open, at the end of the total (s).</summary>
        public float ReleaseSeconds;
        /// <summary>Cutoff while muffled (Hz).</summary>
        public float MuffledHz;
        /// <summary>Cutoff when open (Hz): the mixer's low-pass at its widest.</summary>
        public float OpenHz;

        /// <summary>0.3 s, 700 Hz in 0.03 s, open again over the last 0.1 s.</summary>
        public static HitMuffleSettings Default => new HitMuffleSettings
        {
            TotalSeconds = 0.3f, DropSeconds = 0.03f, ReleaseSeconds = 0.1f, MuffledHz = 700f, OpenHz = 22000f,
        };
    }
}
