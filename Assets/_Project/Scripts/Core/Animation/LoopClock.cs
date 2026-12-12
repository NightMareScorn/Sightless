namespace Sightless.Core
{
    /// <summary>
    /// Start times of looping animation states (idle, walk, talk), one per state (ART-05 playtest fix). A loop starts over
    /// from its first frame only when it comes back after being off the screen longer than the hold; a short gap keeps
    /// its phase, so a loop switched off for a frame or two does not jump back to frame 0.
    /// </summary>
    public sealed class LoopClock
    {
        private readonly double[] _start;
        private readonly double[] _lastShown;
        private readonly double _holdSeconds;

        /// <summary>Clock for <paramref name="states"/> state ids (0 … states − 1).</summary>
        public LoopClock(int states, double holdSeconds)
        {
            _start = new double[states];
            _lastShown = new double[states];
            _holdSeconds = holdSeconds;
            Reset();
        }

        /// <summary>Forgets every loop: the next one shown starts from its first frame.</summary>
        public void Reset()
        {
            for (int i = 0; i < _start.Length; i++)
            {
                _start[i] = 0.0;
                _lastShown[i] = double.NegativeInfinity;
            }
        }

        /// <summary>
        /// Call every frame <paramref name="state"/> is shown, at <paramref name="now"/>: the time its loop started (now
        /// when it was last shown more than the hold ago, or never).
        /// </summary>
        public double StartOf(int state, double now)
        {
            if (now - _lastShown[state] > _holdSeconds) _start[state] = now;
            _lastShown[state] = now;
            return _start[state];
        }
    }
}
