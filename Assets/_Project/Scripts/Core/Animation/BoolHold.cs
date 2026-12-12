namespace Sightless.Core
{
    /// <summary>
    /// A yes/no input for an animation that stays yes for a hold after it was last yes (ART-05 playtest fix): a line ending and
    /// the next one starting, or a one-frame gap, does not switch the state off and on again.
    /// </summary>
    public sealed class BoolHold
    {
        private readonly double _holdSeconds;
        private double _lastTrue = double.NegativeInfinity;

        /// <summary>Holds a yes for <paramref name="holdSeconds"/>.</summary>
        public BoolHold(double holdSeconds) => _holdSeconds = holdSeconds;

        /// <summary>Forgets the last yes.</summary>
        public void Reset() => _lastTrue = double.NegativeInfinity;

        /// <summary>The input at <paramref name="now"/>; returns yes while it was yes within the hold.</summary>
        public bool Sample(double now, bool value)
        {
            if (value) _lastTrue = now;
            return now - _lastTrue <= _holdSeconds;
        }
    }
}
