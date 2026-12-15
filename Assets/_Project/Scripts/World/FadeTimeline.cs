namespace Sightless.World
{
    /// <summary>What a <see cref="FadeTimeline"/> tick passed.</summary>
    public enum FadeEvent
    {
        /// <summary>Nothing new.</summary>
        None,
        /// <summary>The screen just became black: do the cut now. Raised once.</summary>
        Black,
        /// <summary>The screen is light again: over. Raised once.</summary>
        Done,
    }

    /// <summary>
    /// A fade to black and back (the Shrine teleport, DEV-14: 0.3 s darkening, the cut, 0.3 s lightening), as plain C# on
    /// any clock (real time for the teleport).
    /// </summary>
    public sealed class FadeTimeline
    {
        private bool _blackRaised;

        /// <summary>Creates a timeline.</summary>
        public FadeTimeline(double outSeconds = 0.3, double inSeconds = 0.3)
        {
            OutSeconds = outSeconds;
            InSeconds = inSeconds;
        }

        /// <summary>Darkening time (s).</summary>
        public double OutSeconds { get; set; }
        /// <summary>Lightening time (s).</summary>
        public double InSeconds { get; set; }
        /// <summary>True from <see cref="Start"/> until <see cref="FadeEvent.Done"/>.</summary>
        public bool IsRunning { get; private set; }
        /// <summary>When the fade started.</summary>
        public double StartTime { get; private set; } = double.NaN;

        /// <summary>Starts at <paramref name="now"/>.</summary>
        public void Start(double now)
        {
            StartTime = now;
            IsRunning = true;
            _blackRaised = false;
        }

        /// <summary>Darkness at <paramref name="now"/>, 0..1 (0 when not running).</summary>
        public float Darkness(double now)
        {
            if (!IsRunning) return 0f;
            double t = now - StartTime;
            if (t < OutSeconds) return OutSeconds <= 0.0 ? 1f : (float)(t / OutSeconds);
            double back = t - OutSeconds;
            if (back >= InSeconds) return 0f;
            return InSeconds <= 0.0 ? 0f : (float)(1.0 - back / InSeconds);
        }

        /// <summary>Advances to <paramref name="now"/>: <see cref="FadeEvent.Black"/> once, then <see cref="FadeEvent.Done"/> once.</summary>
        public FadeEvent Tick(double now)
        {
            if (!IsRunning) return FadeEvent.None;
            double t = now - StartTime;
            if (!_blackRaised && t >= OutSeconds - 1e-9)
            {
                _blackRaised = true;
                return FadeEvent.Black; // Done, if also reached, comes at the next tick
            }
            if (_blackRaised && t >= OutSeconds + InSeconds - 1e-9)
            {
                IsRunning = false;
                return FadeEvent.Done;
            }
            return FadeEvent.None;
        }
    }
}
