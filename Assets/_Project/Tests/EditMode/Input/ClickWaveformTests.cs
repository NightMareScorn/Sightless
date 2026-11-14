using System;
using NUnit.Framework;
using Sightless.Input.Diagnostics;

namespace Sightless.Tests.Input
{
    /// <summary>DEV-04: procedural metronome click used by the latency probe.</summary>
    public class ClickWaveformTests
    {
        private const int SAMPLE_RATE = 48000;
        private const float FREQUENCY = 1500f;
        private const float DURATION = 0.03f;
        private const float AMPLITUDE = 0.8f;

        [Test]
        public void Generate_LengthMatchesDuration()
        {
            float[] data = ClickWaveform.Generate(SAMPLE_RATE, FREQUENCY, DURATION, AMPLITUDE);

            Assert.AreEqual(1440, data.Length);
        }

        [Test]
        public void Generate_FirstSampleIsPeak_OnsetIsSampleExact()
        {
            float[] data = ClickWaveform.Generate(SAMPLE_RATE, FREQUENCY, DURATION, AMPLITUDE);

            Assert.AreEqual(AMPLITUDE, data[0], 1e-6f);
        }

        [Test]
        public void Generate_NeverExceedsAmplitude()
        {
            float[] data = ClickWaveform.Generate(SAMPLE_RATE, FREQUENCY, DURATION, AMPLITUDE);

            foreach (float s in data) Assert.LessOrEqual(Math.Abs(s), AMPLITUDE + 1e-6f);
        }

        [Test]
        public void Generate_TailHasDecayed()
        {
            float[] data = ClickWaveform.Generate(SAMPLE_RATE, FREQUENCY, DURATION, AMPLITUDE);

            Assert.Less(Math.Abs(data[data.Length - 1]), AMPLITUDE * 0.01f);
        }

        [Test]
        public void Generate_ZeroSampleRate_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => ClickWaveform.Generate(0, FREQUENCY, DURATION, AMPLITUDE));
        }
    }
}
