using System;

namespace Sightless.Core.Timing
{
    /// <summary>
    /// Pure math behind tech doc §2.1: maps the real-time clock (the timeline Input System
    /// event timestamps use, <c>Time.realtimeSinceStartupAsDouble</c>) onto the DSP clock
    /// (<c>AudioSettings.dspTime</c>).
    /// <para>
    /// Once per frame the owner feeds one pair (dspTime, realtime). The raw offset
    /// <c>dspTime − realtime</c> jitters by up to one DSP buffer period because dspTime only
    /// advances when the audio thread finishes a buffer (a sawtooth, e.g. 0–21 ms at
    /// 1024 samples / 48 kHz). The smoothed offset is the sliding mean of the last
    /// <see cref="WindowSize"/> raw offsets, which keeps the estimate within about ±0.5 ms
    /// of its long-run value. The mean sits about half a buffer below the true offset; that
    /// constant bias is part of the output latency the audio calibration (GDD 2.4, 3.4)
    /// measures and subtracts, so it does not affect judgement.
    /// </para>
    /// <para>
    /// If a raw offset differs from the current estimate by more than the reset threshold
    /// (audio device restart, <c>AudioSettings.Reset</c>, a stalled audio thread), the
    /// window is discarded and the estimate restarts from that sample.
    /// </para>
    /// </summary>
    public sealed class DspClockMapper
    {
        /// <summary>Default window: 120 samples ≈ 2 s at 60 fps.</summary>
        public const int DEFAULT_WINDOW_SIZE = 120;

        /// <summary>Default jump (seconds) that discards the window.</summary>
        public const double DEFAULT_RESET_THRESHOLD_SECONDS = 0.25;

        private readonly double[] _samples;
        private readonly double _resetThreshold;
        private int _count;
        private int _head;
        private double _sum;

        /// <param name="windowSize">Number of per-frame samples averaged (≥ 1).</param>
        /// <param name="resetThresholdSeconds">A raw offset this far from the estimate restarts the window (&gt; 0).</param>
        public DspClockMapper(int windowSize = DEFAULT_WINDOW_SIZE,
            double resetThresholdSeconds = DEFAULT_RESET_THRESHOLD_SECONDS)
        {
            if (windowSize < 1) throw new ArgumentOutOfRangeException(nameof(windowSize), "must be at least 1");
            if (!(resetThresholdSeconds > 0.0))
                throw new ArgumentOutOfRangeException(nameof(resetThresholdSeconds), "must be positive");

            _samples = new double[windowSize];
            _resetThreshold = resetThresholdSeconds;
        }

        /// <summary>Maximum number of samples averaged.</summary>
        public int WindowSize => _samples.Length;

        /// <summary>Samples currently in the window.</summary>
        public int SampleCount => _count;

        /// <summary>True once at least one valid sample was added.</summary>
        public bool HasSamples => _count > 0;

        /// <summary>Smoothed <c>dspTime − realtime</c> in seconds; 0 before the first sample.</summary>
        public double Offset => _count == 0 ? 0.0 : _sum / _count;

        /// <summary>The unsmoothed offset of the last accepted sample, for diagnostics.</summary>
        public double LastRawOffset { get; private set; }

        /// <summary>Number of times the window was discarded by the reset threshold.</summary>
        public int ResetCount { get; private set; }

        /// <summary>
        /// Adds one simultaneous reading of both clocks. Samples with
        /// <paramref name="dspTime"/> ≤ 0 are ignored (the audio thread has not started).
        /// </summary>
        /// <returns>True if the sample was accepted.</returns>
        public bool AddSample(double dspTime, double realtime)
        {
            if (!(dspTime > 0.0)) return false;

            double raw = dspTime - realtime;
            if (_count > 0 && Math.Abs(raw - Offset) > _resetThreshold)
            {
                Clear();
                ResetCount++;
            }

            if (_count == _samples.Length)
                _sum -= _samples[_head];
            else
                _count++;

            _samples[_head] = raw;
            _sum += raw;
            _head = (_head + 1) % _samples.Length;
            LastRawOffset = raw;

            // Recompute the sum once per wrap so add/subtract rounding never accumulates.
            if (_head == 0) Resum();
            return true;
        }

        /// <summary>Converts a real-time timestamp (seconds) to the DSP timeline.</summary>
        public double ToDsp(double realtime) => realtime + Offset;

        /// <summary>Discards all samples; <see cref="Offset"/> returns to 0 until the next sample.</summary>
        public void Reset() => Clear();

        private void Clear()
        {
            _count = 0;
            _head = 0;
            _sum = 0.0;
        }

        private void Resum()
        {
            double sum = 0.0;
            for (int i = 0; i < _count; i++) sum += _samples[i];
            _sum = sum;
        }
    }
}
