using System;
using NUnit.Framework;
using Sightless.Core.Timing;

namespace Sightless.Tests.Input
{
    /// <summary>
    /// DEV-04: the dsp/realtime clock mapping of tech doc §2.1
    /// (dspOffset = Smooth(dspTime − realtime); tInput = ctx.time + dspOffset).
    /// </summary>
    public class DspClockMapperTests
    {
        private const double TOLERANCE = 1e-9;
        private const double MS = 0.001;

        // Realistic worst case: 1024-sample DSP buffer at 48 kHz, 60 fps sampling.
        private const double BUFFER_PERIOD = 1024.0 / 48000.0;
        private const double FRAME_DT = 1.0 / 60.0;
        private const double TRUE_OFFSET = 3.25;
        private const double START_REALTIME = 10.0;

        [Test]
        public void Constructor_WindowBelowOne_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new DspClockMapper(0, 0.25));
        }

        [Test]
        public void Constructor_NonPositiveResetThreshold_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new DspClockMapper(10, 0.0));
        }

        [Test]
        public void Offset_NoSamples_IsZeroAndHasSamplesFalse()
        {
            var mapper = new DspClockMapper();

            Assert.IsFalse(mapper.HasSamples);
            Assert.AreEqual(0.0, mapper.Offset, TOLERANCE);
        }

        [Test]
        public void AddSample_FirstSample_OffsetIsDspMinusRealtime()
        {
            var mapper = new DspClockMapper();

            bool accepted = mapper.AddSample(dspTime: 12.5, realtime: 10.0);

            Assert.IsTrue(accepted);
            Assert.AreEqual(2.5, mapper.Offset, TOLERANCE);
            Assert.AreEqual(2.5, mapper.LastRawOffset, TOLERANCE);
        }

        [Test]
        public void AddSample_DspNotStarted_IsIgnored()
        {
            var mapper = new DspClockMapper();

            bool accepted = mapper.AddSample(dspTime: 0.0, realtime: 4.0);

            Assert.IsFalse(accepted);
            Assert.IsFalse(mapper.HasSamples);
        }

        [Test]
        public void ToDsp_ConstantOffset_AddsOffsetToRealtime()
        {
            var mapper = new DspClockMapper();
            for (int i = 0; i < 10; i++) mapper.AddSample(5.0 + i * FRAME_DT, 1.0 + i * FRAME_DT);

            double dsp = mapper.ToDsp(7.0);

            Assert.AreEqual(11.0, dsp, TOLERANCE);
        }

        [Test]
        public void AddSample_MoreThanWindow_AveragesOnlyLastWindow()
        {
            var mapper = new DspClockMapper(windowSize: 3, resetThresholdSeconds: 0.25);
            double[] offsets = { 1.00, 1.01, 1.02, 1.03, 1.04 };

            for (int i = 0; i < offsets.Length; i++) mapper.AddSample(10.0 + i + offsets[i], 10.0 + i);

            Assert.AreEqual(3, mapper.SampleCount);
            Assert.AreEqual((1.02 + 1.03 + 1.04) / 3.0, mapper.Offset, TOLERANCE);
        }

        [Test]
        public void AddSample_JumpBeyondThreshold_RestartsFromNewSample()
        {
            var mapper = new DspClockMapper(windowSize: 120, resetThresholdSeconds: 0.25);
            for (int i = 0; i < 50; i++) mapper.AddSample(11.0 + i * FRAME_DT, 10.0 + i * FRAME_DT);

            mapper.AddSample(20.0, 18.0); // offset jumps from 1.0 to 2.0 (audio device restart)

            Assert.AreEqual(2.0, mapper.Offset, TOLERANCE);
            Assert.AreEqual(1, mapper.SampleCount);
            Assert.AreEqual(1, mapper.ResetCount);
        }

        [Test]
        public void AddSample_ChangeWithinThreshold_IsAveragedNotReset()
        {
            var mapper = new DspClockMapper(windowSize: 4, resetThresholdSeconds: 0.25);
            mapper.AddSample(11.0, 10.0);  // offset 1.0

            mapper.AddSample(11.12, 10.0); // offset 1.12, within 0.25

            Assert.AreEqual(1.06, mapper.Offset, TOLERANCE);
            Assert.AreEqual(0, mapper.ResetCount);
        }

        [Test]
        public void Reset_AfterSamples_ClearsWindow()
        {
            var mapper = new DspClockMapper();
            mapper.AddSample(11.0, 10.0);

            mapper.Reset();

            Assert.IsFalse(mapper.HasSamples);
            Assert.AreEqual(0.0, mapper.Offset, TOLERANCE);
        }

        [Test]
        public void AddSample_QuantizedDspSawtooth_SmoothedOffsetStaysWithinOneMs()
        {
            // dspTime only advances once per audio buffer, so the raw offset is a 21 ms sawtooth.
            // The sliding mean must settle about half a buffer below the true offset and stay put.
            var mapper = new DspClockMapper(windowSize: 120, resetThresholdSeconds: 0.25);
            double expected = TRUE_OFFSET - BUFFER_PERIOD / 2.0;
            double minRaw = double.MaxValue, maxRaw = double.MinValue;
            double minSmoothed = double.MaxValue, maxSmoothed = double.MinValue;

            for (int i = 0; i < 1200; i++)
            {
                double realtime = START_REALTIME + i * FRAME_DT;
                double dsp = Math.Floor((realtime + TRUE_OFFSET) / BUFFER_PERIOD) * BUFFER_PERIOD;
                mapper.AddSample(dsp, realtime);

                if (i < 120) continue; // window still filling
                minRaw = Math.Min(minRaw, mapper.LastRawOffset);
                maxRaw = Math.Max(maxRaw, mapper.LastRawOffset);
                minSmoothed = Math.Min(minSmoothed, mapper.Offset);
                maxSmoothed = Math.Max(maxSmoothed, mapper.Offset);
                Assert.AreEqual(expected, mapper.Offset, 1.0 * MS, $"frame {i}");
            }

            Assert.Greater(maxRaw - minRaw, 15.0 * MS, "fixture must actually jitter");
            Assert.Less(maxSmoothed - minSmoothed, 1.0 * MS);
            Assert.AreEqual(0, mapper.ResetCount);
        }
    }
}
