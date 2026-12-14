using System;
using System.Collections.Generic;

namespace Sightless.Enemies
{
    /// <summary>
    /// How many hits the next combo of an enemy has (DEV-28, GDD 3.2 and 5.6: "the eye says when, the ear says how many").
    /// Plain C#, deterministic for a seed.
    /// <list type="bullet">
    /// <item>A pattern (non-empty): its values in order, over and over (the Prologue Spearman: 1, 2, 1, 2…).</item>
    /// <item>Otherwise a uniform pick in [<see cref="MinHits"/>, <see cref="MaxHits"/>], never the same number three combos in
    /// a row (user decision 14/12): after two equal combos that number is left out of the next pick. A range of one value
    /// always gives that value.</item>
    /// </list>
    /// </summary>
    public sealed class HitCountPicker
    {
        private readonly int[] _pattern;
        private readonly Random _rng;
        private int _patternIndex;
        private int _last = -1;
        private int _beforeLast = -1;

        /// <summary>Creates a picker.</summary>
        /// <param name="minHits">Fewest hits (at least 1).</param>
        /// <param name="maxHits">Most hits (at least <paramref name="minHits"/>).</param>
        /// <param name="pattern">Fixed sequence used instead of the random pick when not empty (values at least 1).</param>
        /// <param name="seed">Seed of the random pick.</param>
        public HitCountPicker(int minHits, int maxHits, IReadOnlyList<int> pattern, int seed)
        {
            MinHits = Math.Max(1, minHits);
            MaxHits = Math.Max(MinHits, maxHits);
            _pattern = new int[pattern?.Count ?? 0];
            for (int i = 0; i < _pattern.Length; i++) _pattern[i] = Math.Max(1, pattern[i]);
            _rng = new Random(seed);
        }

        /// <summary>A picker that always gives <paramref name="hits"/>.</summary>
        public static HitCountPicker Fixed(int hits) => new HitCountPicker(hits, hits, null, 0);

        /// <summary>Fewest hits of the random pick.</summary>
        public int MinHits { get; }
        /// <summary>Most hits of the random pick.</summary>
        public int MaxHits { get; }
        /// <summary>True when a fixed pattern is used.</summary>
        public bool UsesPattern => _pattern.Length > 0;
        /// <summary>The largest number of hits this picker can give.</summary>
        public int MostHits
        {
            get
            {
                if (!UsesPattern) return MaxHits;
                int most = 1;
                foreach (int h in _pattern) most = Math.Max(most, h);
                return most;
            }
        }

        /// <summary>The hits of the next combo.</summary>
        public int Next()
        {
            int hits;
            if (UsesPattern)
            {
                hits = _pattern[_patternIndex];
                _patternIndex = (_patternIndex + 1) % _pattern.Length;
            }
            else
            {
                bool excludeLast = MaxHits > MinHits && _last >= 0 && _last == _beforeLast;
                int choices = MaxHits - MinHits + 1 - (excludeLast ? 1 : 0);
                hits = MinHits + _rng.Next(choices);
                if (excludeLast && hits >= _last) hits++;
            }
            _beforeLast = _last;
            _last = hits;
            return hits;
        }

        /// <summary>
        /// A seed that is the same on every run for the same text (FNV-1a; <c>string.GetHashCode</c> is not guaranteed
        /// stable). Each enemy seeds its picker with its name.
        /// </summary>
        public static int StableSeed(string text)
        {
            unchecked
            {
                uint h = 2166136261;
                foreach (char c in text ?? string.Empty)
                {
                    h ^= c;
                    h *= 16777619;
                }
                return (int)h;
            }
        }
    }
}
