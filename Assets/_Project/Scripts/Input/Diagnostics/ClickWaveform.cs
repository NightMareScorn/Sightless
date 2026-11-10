using System;

namespace Sightless.Input.Diagnostics
{
    /// <summary>
    /// Generates a short metronome click: a sine burst with an exponential decay that starts
    /// at full level on sample 0 (a sharp, well-defined onset is what makes the tick usable
    /// as a timing reference). Mono samples in −1..1, ready for <c>AudioClip.SetData</c>.
    /// </summary>
    /// <example>
    /// <code>
    /// float[] data = ClickWaveform.Generate(48000, 1500f, 0.03f, 0.8f);
    /// </code>
    /// </example>
    public static class ClickWaveform
    {
        /// <summary>Decay so the envelope reaches about −60 dB at the end of the click.</summary>
        private const double DECAY_TO_END = 6.9;

        /// <param name="sampleRate">Samples per second (&gt; 0).</param>
        /// <param name="frequencyHz">Tone of the click (&gt; 0).</param>
        /// <param name="durationSeconds">Length (&gt; 0).</param>
        /// <param name="amplitude">Peak level, 0..1.</param>
        public static float[] Generate(int sampleRate, float frequencyHz, float durationSeconds, float amplitude)
        {
            if (sampleRate <= 0) throw new ArgumentOutOfRangeException(nameof(sampleRate));
            if (!(frequencyHz > 0f)) throw new ArgumentOutOfRangeException(nameof(frequencyHz));
            if (!(durationSeconds > 0f)) throw new ArgumentOutOfRangeException(nameof(durationSeconds));

            double amp = Math.Min(1.0, Math.Max(0.0, amplitude));
            int length = Math.Max(1, (int)Math.Round(durationSeconds * sampleRate));
            var samples = new float[length];
            for (int i = 0; i < length; i++)
            {
                double t = (double)i / sampleRate;
                double envelope = Math.Exp(-DECAY_TO_END * i / length);
                // Cosine so the first sample is the peak: the onset is sample-exact.
                samples[i] = (float)(amp * envelope * Math.Cos(2.0 * Math.PI * frequencyHz * t));
            }
            return samples;
        }
    }
}
