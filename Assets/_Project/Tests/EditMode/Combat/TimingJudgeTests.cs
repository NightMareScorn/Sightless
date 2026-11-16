using NUnit.Framework;
using Sightless.Combat;

namespace Sightless.Tests.Combat
{
    /// <summary>
    /// TEST-02: Δ judgement boundaries of GDD 2.4. Δ = t_active - (t_input - t_audio_offset), positive = early.
    /// Perfect: -0.033 ≤ Δ ≤ window; Partial: window &lt; Δ ≤ window + 0.030; anything else is outside.
    /// The boundary numbers ARE the point, so they are named constants taken from the GDD.
    /// </summary>
    public class TimingJudgeTests
    {
        private const double WINDOW_AREA1 = 0.220;      // GDD 2.4: Prologue, Listening Hall, Area 1
        private const double WINDOW_AREA2 = 0.180;      // GDD 2.4: from Area 2
        private const double DDA_MAX_BONUS = 0.060;     // GDD 2.4: DDA adds up to 60 ms
        private const double PARTIAL_EXTENSION = 0.030; // GDD 2.4
        private const double LATE_TOLERANCE = 0.033;    // GDD 2.4
        private const double MASH_INTERVAL = 0.3;       // GDD 2.4
        private const double MASH_SCALE = 0.5;          // GDD 2.4: Perfect window halved
        private const double ONE_MS = 0.001;

        private static JudgementWindows Area1 =>
            new JudgementWindows(WINDOW_AREA1, PARTIAL_EXTENSION, LATE_TOLERANCE, MASH_INTERVAL, MASH_SCALE);

        [Test]
        public void GddDefault_MatchesGddNumbers()
        {
            JudgementWindows w = JudgementWindows.GddDefault;
            Assert.AreEqual(WINDOW_AREA1, w.PerfectWindow, 1e-12);
            Assert.AreEqual(PARTIAL_EXTENSION, w.PartialExtension, 1e-12);
            Assert.AreEqual(LATE_TOLERANCE, w.LateTolerance, 1e-12);
            Assert.AreEqual(MASH_INTERVAL, w.MashInterval, 1e-12);
            Assert.AreEqual(MASH_SCALE, w.MashPerfectScale, 1e-12);
        }

        [Test]
        public void ComputeDelta_EarlyPressIsPositive()
        {
            Assert.AreEqual(0.1, TimingJudge.ComputeDelta(10.0, 9.9, 0.0), 1e-9);
        }

        [Test]
        public void ComputeDelta_LatePressIsNegative()
        {
            Assert.AreEqual(-0.05, TimingJudge.ComputeDelta(10.0, 10.05, 0.0), 1e-9);
        }

        [Test]
        public void ComputeDelta_SubtractsAudioOffsetFromInput()
        {
            // Pressed 80 ms after T, but the headphones are 50 ms late: perceived 30 ms late.
            Assert.AreEqual(-0.03, TimingJudge.ComputeDelta(10.0, 10.08, 0.05), 1e-9);
        }

        [Test]
        public void Classify_ExactHit_IsPerfect() =>
            Assert.AreEqual(TimingBand.Perfect, TimingJudge.Classify(0.0, Area1));

        [Test]
        public void Classify_PerfectUpperEdge_IsPerfect() =>
            Assert.AreEqual(TimingBand.Perfect, TimingJudge.Classify(WINDOW_AREA1, Area1));

        [Test]
        public void Classify_JustAbovePerfectWindow_IsPartial() =>
            Assert.AreEqual(TimingBand.Partial, TimingJudge.Classify(WINDOW_AREA1 + ONE_MS, Area1));

        [Test]
        public void Classify_PerfectLowerEdge_IsPerfect() =>
            Assert.AreEqual(TimingBand.Perfect, TimingJudge.Classify(-LATE_TOLERANCE, Area1));

        [Test]
        public void Classify_JustLaterThanLateTolerance_IsTooLate() =>
            Assert.AreEqual(TimingBand.TooLate, TimingJudge.Classify(-LATE_TOLERANCE - ONE_MS, Area1));

        [Test]
        public void Classify_PartialUpperEdge_IsPartial() =>
            Assert.AreEqual(TimingBand.Partial, TimingJudge.Classify(WINDOW_AREA1 + PARTIAL_EXTENSION, Area1));

        [Test]
        public void Classify_JustAbovePartial_IsTooEarly() =>
            Assert.AreEqual(TimingBand.TooEarly, TimingJudge.Classify(WINDOW_AREA1 + PARTIAL_EXTENSION + ONE_MS, Area1));

        [Test]
        public void Classify_Area2Window_ShiftsBoundaries()
        {
            JudgementWindows w = Area1.WithPerfectWindow(WINDOW_AREA2);
            Assert.AreEqual(TimingBand.Perfect, TimingJudge.Classify(WINDOW_AREA2, w));
            Assert.AreEqual(TimingBand.Partial, TimingJudge.Classify(WINDOW_AREA2 + ONE_MS, w));
            Assert.AreEqual(TimingBand.Partial, TimingJudge.Classify(WINDOW_AREA2 + PARTIAL_EXTENSION, w));
            Assert.AreEqual(TimingBand.TooEarly, TimingJudge.Classify(WINDOW_AREA2 + PARTIAL_EXTENSION + ONE_MS, w));
            Assert.AreEqual(TimingBand.Perfect, TimingJudge.Classify(-LATE_TOLERANCE, w));
        }

        [Test]
        public void Classify_DdaBonus_WidensPerfect()
        {
            JudgementWindows w = Area1.WithPerfectWindow(WINDOW_AREA1 + DDA_MAX_BONUS);
            Assert.AreEqual(TimingBand.Perfect, TimingJudge.Classify(WINDOW_AREA1 + DDA_MAX_BONUS, w));
            Assert.AreEqual(TimingBand.Partial, TimingJudge.Classify(WINDOW_AREA1 + DDA_MAX_BONUS + ONE_MS, w));
        }

        [Test]
        public void Classify_Mashed_HalvesPerfectOnly()
        {
            double half = WINDOW_AREA1 * MASH_SCALE; // 0.110
            Assert.AreEqual(TimingBand.Perfect, TimingJudge.Classify(half, Area1, mashed: true));
            Assert.AreEqual(TimingBand.Partial, TimingJudge.Classify(half + ONE_MS, Area1, mashed: true));
            Assert.AreEqual(TimingBand.Partial, TimingJudge.Classify(WINDOW_AREA1 + PARTIAL_EXTENSION, Area1, mashed: true));
            Assert.AreEqual(TimingBand.TooEarly, TimingJudge.Classify(WINDOW_AREA1 + PARTIAL_EXTENSION + ONE_MS, Area1, mashed: true));
            Assert.AreEqual(TimingBand.Perfect, TimingJudge.Classify(-LATE_TOLERANCE, Area1, mashed: true));
        }
    }
}
