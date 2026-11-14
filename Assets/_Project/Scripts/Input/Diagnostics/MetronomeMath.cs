using System;

namespace Sightless.Input.Diagnostics
{
    /// <summary>
    /// Pure timing math for a metronome grid on the DSP timeline: tick k plays at
    /// <c>firstTick + k · period</c>. Used by the DEV-04 latency probe.
    /// </summary>
    /// <example>
    /// <code>
    /// double period = MetronomeMath.PeriodFromBpm(120);              // 0.5 s
    /// double delta = MetronomeMath.DeltaToNearestTick(10.53, 10.0, period); // +0.03 s (late)
    /// </code>
    /// </example>
    public static class MetronomeMath
    {
        /// <summary>Seconds per beat for <paramref name="bpm"/> (&gt; 0).</summary>
        public static double PeriodFromBpm(double bpm)
        {
            if (!(bpm > 0.0)) throw new ArgumentOutOfRangeException(nameof(bpm), "must be positive");
            return 60.0 / bpm;
        }

        /// <summary>Index of the tick nearest to <paramref name="time"/> (may be negative before the first tick).</summary>
        public static long NearestTickIndex(double time, double firstTick, double period)
        {
            RequirePositive(period);
            return (long)Math.Floor((time - firstTick) / period + 0.5);
        }

        /// <summary>Time of tick <paramref name="index"/>.</summary>
        public static double TickTime(long index, double firstTick, double period) => firstTick + index * period;

        /// <summary>
        /// Δ = <paramref name="time"/> − nearest tick, in seconds: positive = late, negative = early.
        /// Always within ±period / 2 (exactly half a period rounds to the later tick).
        /// </summary>
        public static double DeltaToNearestTick(double time, double firstTick, double period)
        {
            long k = NearestTickIndex(time, firstTick, period);
            return time - TickTime(k, firstTick, period);
        }

        /// <summary>
        /// Index of the first tick at or after <paramref name="time"/>; never below 0.
        /// Lets a scheduler that missed ticks (frame hitch) skip ahead without leaving the grid.
        /// </summary>
        public static long FirstTickIndexAtOrAfter(double time, double firstTick, double period)
        {
            RequirePositive(period);
            long k = (long)Math.Ceiling((time - firstTick) / period);
            return Math.Max(0L, k);
        }

        private static void RequirePositive(double period)
        {
            if (!(period > 0.0)) throw new ArgumentOutOfRangeException(nameof(period), "must be positive");
        }
    }
}
