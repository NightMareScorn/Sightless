using System;

namespace Sightless.Input.Diagnostics
{
    /// <summary>
    /// Running count, mean, sample standard deviation, min and max (Welford's algorithm),
    /// O(1) memory. Used by the DEV-04 latency probe to show whether press Δ is stable.
    /// </summary>
    /// <example>
    /// <code>
    /// var stats = new RunningStats();
    /// stats.Add(12.0); stats.Add(18.0);
    /// // stats.Mean == 15, stats.StdDev ≈ 4.24
    /// </code>
    /// </example>
    public sealed class RunningStats
    {
        private double _m2;

        /// <summary>Number of values added.</summary>
        public int Count { get; private set; }

        /// <summary>Mean; 0 when empty.</summary>
        public double Mean { get; private set; }

        /// <summary>Smallest value; 0 when empty.</summary>
        public double Min { get; private set; }

        /// <summary>Largest value; 0 when empty.</summary>
        public double Max { get; private set; }

        /// <summary>Sample variance (divides by n − 1); 0 with fewer than two values.</summary>
        public double Variance => Count > 1 ? _m2 / (Count - 1) : 0.0;

        /// <summary>Sample standard deviation; 0 with fewer than two values.</summary>
        public double StdDev => Math.Sqrt(Variance);

        /// <summary>Adds one value.</summary>
        public void Add(double value)
        {
            Count++;
            if (Count == 1)
            {
                Mean = value;
                Min = value;
                Max = value;
                _m2 = 0.0;
                return;
            }

            double delta = value - Mean;
            Mean += delta / Count;
            _m2 += delta * (value - Mean);
            if (value < Min) Min = value;
            if (value > Max) Max = value;
        }

        /// <summary>Clears all values.</summary>
        public void Reset()
        {
            Count = 0;
            Mean = 0.0;
            Min = 0.0;
            Max = 0.0;
            _m2 = 0.0;
        }
    }
}
