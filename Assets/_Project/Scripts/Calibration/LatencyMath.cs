using System;
using System.Collections.Generic;

namespace Sightless.Calibration
{
    /// <summary>The outcome of one latency run (<see cref="LatencyMath.Evaluate"/>).</summary>
    public readonly struct LatencyResult
    {
        /// <summary>Ticks that got a press within the window.</summary>
        public readonly int ValidCount;
        /// <summary>True when too few ticks got a press: the run does not count and is repeated.</summary>
        public readonly bool TooFew;
        /// <summary>Mean of press − tick in ms, rounded and clamped to the allowed range (0 when <see cref="TooFew"/>).</summary>
        public readonly int OffsetMs;
        /// <summary>The same mean before the clamp, in ms (diagnostics).</summary>
        public readonly double MeanMs;

        /// <summary>True when the delay is large enough to suggest wireless headphones.</summary>
        public bool ShowWirelessAdvice => !TooFew && OffsetMs > LatencyMath.WIRELESS_ADVICE_MS;

        internal LatencyResult(int valid, bool tooFew, int offsetMs, double meanMs)
        {
            ValidCount = valid;
            TooFew = tooFew;
            OffsetMs = offsetMs;
            MeanMs = meanMs;
        }
    }

    /// <summary>
    /// The latency step of the calibration (GDD 3.4 step 2, DEV-11): for each measured tick the nearest press within ±300 ms
    /// counts, extra presses are ignored, fewer than 6 valid ticks means "try again", and the offset is the mean of
    /// press − tick clamped to −50…+250 ms. Pure maths on dsp seconds.
    /// </summary>
    public static class LatencyMath
    {
        /// <summary>A press counts for a tick when it is at most this far from it (s).</summary>
        public const double WINDOW_SECONDS = 0.3;
        /// <summary>Fewer valid ticks than this and the run is repeated.</summary>
        public const int MIN_VALID = 6;
        /// <summary>Lowest offset (ms).</summary>
        public const int MIN_OFFSET_MS = -50;
        /// <summary>Highest offset (ms).</summary>
        public const int MAX_OFFSET_MS = 250;
        /// <summary>Above this the result carries the advice on wireless headphones (ms).</summary>
        public const int WIRELESS_ADVICE_MS = 120;

        /// <summary>
        /// Matches presses to ticks and gives the offset. A press belongs to the tick it is nearest to, and a tick takes the
        /// nearest press that belongs to it, so one press never counts twice and extra presses are dropped.
        /// </summary>
        public static LatencyResult Evaluate(IReadOnlyList<double> ticks, IReadOnlyList<double> presses)
        {
            double sum = 0.0;
            int valid = 0;
            var best = new double[ticks.Count];
            var has = new bool[ticks.Count];
            foreach (double press in presses)
            {
                int nearest = -1;
                double nearestDistance = double.MaxValue;
                for (int i = 0; i < ticks.Count; i++)
                {
                    double d = Math.Abs(press - ticks[i]);
                    if (d < nearestDistance)
                    {
                        nearestDistance = d;
                        nearest = i;
                    }
                }
                if (nearest < 0 || nearestDistance > WINDOW_SECONDS + 1e-9) continue;
                if (!has[nearest] || nearestDistance < Math.Abs(best[nearest] - ticks[nearest]))
                {
                    best[nearest] = press;
                    has[nearest] = true;
                }
            }
            for (int i = 0; i < ticks.Count; i++)
            {
                if (!has[i]) continue;
                sum += best[i] - ticks[i];
                valid++;
            }
            if (valid < MIN_VALID) return new LatencyResult(valid, true, 0, 0.0);
            double meanMs = sum / valid * 1000.0;
            int offset = (int)Math.Round(meanMs, MidpointRounding.AwayFromZero);
            return new LatencyResult(valid, false, Math.Max(MIN_OFFSET_MS, Math.Min(MAX_OFFSET_MS, offset)), meanMs);
        }

        /// <summary>Time of tick <paramref name="index"/> of a run that starts at <paramref name="first"/> with the beat <paramref name="period"/>.</summary>
        public static double TickTime(int index, double first, double period) => first + index * period;
    }

    /// <summary>Side of a bell in the left/right test.</summary>
    public enum BellSide
    {
        /// <summary>Panned hard left.</summary>
        Left = -1,
        /// <summary>Panned hard right.</summary>
        Right = 1,
    }

    /// <summary>The left/right test of the calibration (GDD 3.4 step 1, DEV-11): four bells, two a side, in random order.</summary>
    public static class BellTest
    {
        /// <summary>Bells in a run.</summary>
        public const int COUNT = 4;
        /// <summary>This many wrong answers or more suggest swapped channels.</summary>
        public const int WRONG_TO_OFFER_SWAP = 2;

        /// <summary>Two left and two right bells in random order.</summary>
        public static BellSide[] Generate(Random rng)
        {
            var bells = new[] { BellSide.Left, BellSide.Left, BellSide.Right, BellSide.Right };
            for (int i = bells.Length - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (bells[i], bells[j]) = (bells[j], bells[i]);
            }
            return bells;
        }

        /// <summary>Hard pan (±1) of a bell, after the current swap setting.</summary>
        public static float Pan(BellSide side, bool swapped) => Sightless.Settings.PanSwap.Apply((float)side, swapped);

        /// <summary>Answers that differ from the bells.</summary>
        public static int CountWrong(IReadOnlyList<BellSide> bells, IReadOnlyList<BellSide> answers)
        {
            int wrong = 0;
            for (int i = 0; i < bells.Count; i++)
                if (i >= answers.Count || answers[i] != bells[i]) wrong++;
            return wrong;
        }

        /// <summary>True when the run suggests the player's left and right are swapped.</summary>
        public static bool OffersSwap(int wrong) => wrong >= WRONG_TO_OFFER_SWAP;
    }
}
