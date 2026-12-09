using System;
using UnityEngine;

namespace Sightless.Combat
{
    /// <summary>
    /// Timing windows of GDD 2.4. All values in seconds. Serialized inside
    /// <see cref="CombatJudgementConfig"/> so designers tune them without code.
    /// </summary>
    [Serializable]
    public struct JudgementWindows
    {
        [Tooltip("Perfect window (s): Perfect when -lateTolerance <= Δ <= this. GDD 2.4: 0.220 in Prologue, Listening Hall and Area 1; 0.180 from Area 2; DDA adds up to 0.060.")]
        [SerializeField] private double perfectWindow;

        [Tooltip("Partial band (s) on the early side: Partial when perfectWindow < Δ <= perfectWindow + this. GDD 2.4: 0.030.")]
        [SerializeField] private double partialExtension;

        [Tooltip("Late tolerance (s): Δ may go down to -this and still count. GDD 2.4: 0.033.")]
        [SerializeField] private double lateTolerance;

        [Tooltip("Anti-mash (s): a Parry (or Strike) pressed less than this after the previous one of the same kind gets a reduced Perfect window. GDD 2.4: 0.3.")]
        [SerializeField] private double mashInterval;

        [Tooltip("Anti-mash: Perfect window multiplier for a mashed Parry or Strike. GDD 2.4: 0.5 (half).")]
        [SerializeField] private double mashPerfectScale;

        /// <summary>Creates a window set.</summary>
        public JudgementWindows(double perfectWindow, double partialExtension, double lateTolerance,
            double mashInterval, double mashPerfectScale)
        {
            this.perfectWindow = perfectWindow;
            this.partialExtension = partialExtension;
            this.lateTolerance = lateTolerance;
            this.mashInterval = mashInterval;
            this.mashPerfectScale = mashPerfectScale;
        }

        /// <summary>GDD 2.4 values for Prologue, Listening Hall and Area 1.</summary>
        public static JudgementWindows GddDefault => new JudgementWindows(0.220, 0.030, 0.033, 0.3, 0.5);

        /// <summary>Perfect window upper bound on Δ (s).</summary>
        public double PerfectWindow => perfectWindow;
        /// <summary>Width of the early Partial band beyond the Perfect window (s).</summary>
        public double PartialExtension => partialExtension;
        /// <summary>How far Δ may be negative (late) and still count (s).</summary>
        public double LateTolerance => lateTolerance;
        /// <summary>Repeat-Parry interval below which the anti-mash rule applies (s).</summary>
        public double MashInterval => mashInterval;
        /// <summary>Perfect window multiplier for a mashed press.</summary>
        public double MashPerfectScale => mashPerfectScale;

        /// <summary>Largest Δ that is still Partial: PerfectWindow + PartialExtension. Not reduced by mashing.</summary>
        public double EarliestAccepted => perfectWindow + partialExtension;

        /// <summary>Returns a copy with a different Perfect window (area change, DDA bonus).</summary>
        public JudgementWindows WithPerfectWindow(double window) =>
            new JudgementWindows(window, partialExtension, lateTolerance, mashInterval, mashPerfectScale);
    }

    /// <summary>Where a Δ falls relative to the windows.</summary>
    public enum TimingBand
    {
        /// <summary>Δ &gt; PerfectWindow + PartialExtension: before anything counts.</summary>
        TooEarly = 0,
        /// <summary>-LateTolerance &lt;= Δ &lt;= PerfectWindow (halved when mashed).</summary>
        Perfect = 1,
        /// <summary>Perfect upper bound &lt; Δ &lt;= PerfectWindow + PartialExtension.</summary>
        Partial = 2,
        /// <summary>Δ &lt; -LateTolerance.</summary>
        TooLate = 3,
    }

    /// <summary>
    /// Pure timing maths of GDD 2.4. No Unity state, so it is unit-tested directly (TEST-02).
    /// </summary>
    public static class TimingJudge
    {
        /// <summary>
        /// Tolerance on every boundary comparison (1 µs). Δ is a difference of two dsp-clock
        /// doubles, so a press exactly on a boundary can land a few ulps outside it; boundaries are
        /// inclusive as the GDD table states, and 1 µs is far below anything a player can produce.
        /// </summary>
        public const double BOUNDARY_EPSILON = 1e-6;

        /// <summary>
        /// GDD 2.4 / tech doc §2.1: Δ = t_active - (t_input - t_audio_offset).
        /// Positive Δ = the press came before the attack's Active phase (early).
        /// </summary>
        public static double ComputeDelta(double activeTime, double inputTime, double audioOffset) =>
            activeTime - (inputTime - audioOffset);

        /// <summary>Upper Δ bound of the Perfect band for this press.</summary>
        public static double PerfectUpperBound(in JudgementWindows windows, bool mashed) =>
            mashed ? windows.PerfectWindow * windows.MashPerfectScale : windows.PerfectWindow;

        /// <summary>
        /// Classifies Δ. Inclusive boundaries: Δ = -LateTolerance and Δ = PerfectWindow are Perfect;
        /// Δ = PerfectWindow + PartialExtension is Partial.
        /// A mashed press only shrinks the Perfect band; the part it loses becomes Partial
        /// (the Partial upper bound stays PerfectWindow + PartialExtension).
        /// </summary>
        public static TimingBand Classify(double delta, in JudgementWindows windows, bool mashed = false)
        {
            if (delta < -windows.LateTolerance - BOUNDARY_EPSILON) return TimingBand.TooLate;
            if (delta <= PerfectUpperBound(windows, mashed) + BOUNDARY_EPSILON) return TimingBand.Perfect;
            if (delta <= windows.EarliestAccepted + BOUNDARY_EPSILON) return TimingBand.Partial;
            return TimingBand.TooEarly;
        }

        /// <summary>True when Δ lies anywhere in the accepted range (Perfect or Partial).</summary>
        public static bool IsInsideWindow(double delta, in JudgementWindows windows)
        {
            TimingBand band = Classify(delta, windows);
            return band == TimingBand.Perfect || band == TimingBand.Partial;
        }
    }
}
