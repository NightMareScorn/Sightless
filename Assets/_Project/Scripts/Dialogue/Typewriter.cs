using System;

namespace Sightless.Dialogue
{
    /// <summary>
    /// Types a line out at a fixed speed (GDD 3.6: 40 characters/s, every character counted, spaces included). Pure; the
    /// caller passes the time (unscaled seconds), so tests use made-up times.
    /// </summary>
    public sealed class Typewriter
    {
        private const double EPS = 1e-6; // float noise in (now − start) × speed
        private double _start;
        private double _revealedAt = double.PositiveInfinity;

        /// <summary>Characters in the line.</summary>
        public int Length { get; private set; }
        /// <summary>Characters per second.</summary>
        public float CharactersPerSecond { get; private set; } = 40f;
        /// <summary>When typing started.</summary>
        public double StartTime => _start;
        /// <summary>True after <see cref="RevealAll"/> for this line.</summary>
        public bool WasRevealed => !double.IsPositiveInfinity(_revealedAt);

        /// <summary>Starts typing a line of <paramref name="length"/> characters at <paramref name="now"/>.</summary>
        public void Start(int length, double now, float charactersPerSecond)
        {
            Length = Math.Max(0, length);
            CharactersPerSecond = Math.Max(1f, charactersPerSecond);
            _start = now;
            _revealedAt = double.PositiveInfinity;
        }

        /// <summary>Characters shown at <paramref name="now"/>: ⌊(now − start) × speed⌋, at most the length.</summary>
        public int VisibleCount(double now)
        {
            if (now >= _revealedAt) return Length;
            double n = Math.Floor((now - _start) * CharactersPerSecond + EPS);
            if (n <= 0) return 0;
            return n >= Length ? Length : (int)n;
        }

        /// <summary>True when every character is shown at <paramref name="now"/>.</summary>
        public bool IsComplete(double now) => VisibleCount(now) >= Length;

        /// <summary>Shows the rest at once (the first E / Enter press).</summary>
        public void RevealAll(double now)
        {
            if (now < _revealedAt) _revealedAt = now;
        }

        /// <summary>When the line is (or will be) complete: the natural end of typing, or the reveal if earlier.</summary>
        public double CompletedAt => Math.Min(_start + Length / (double)CharactersPerSecond, _revealedAt);
    }
}
