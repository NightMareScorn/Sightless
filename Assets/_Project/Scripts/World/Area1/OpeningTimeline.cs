using System;

namespace Sightless.World
{
    /// <summary>Where the opening of an area is.</summary>
    public enum OpeningStage
    {
        /// <summary>From black to light.</summary>
        FadeIn,
        /// <summary>The Master speaks.</summary>
        Talking,
        /// <summary>The gate has just opened; the controls come back after a moment.</summary>
        GateOpen,
        /// <summary>Over: the Disciple may move.</summary>
        Done,
    }

    /// <summary>
    /// The opening of Area 1 (LD-02 spec C) as pure logic on any clock: black → light, the Master's lines, the gate opens,
    /// the controls come back. Each stage follows from the one before, so an interrupted dialogue still opens the gate.
    /// </summary>
    public sealed class OpeningTimeline
    {
        private readonly double _fadeSeconds;
        private readonly double _gateSeconds;
        private double _since = double.NaN;

        /// <param name="fadeSeconds">Black to light (s).</param>
        /// <param name="gateSeconds">From the gate opening to the controls coming back (s).</param>
        public OpeningTimeline(double fadeSeconds, double gateSeconds)
        {
            _fadeSeconds = Math.Max(0.0, fadeSeconds);
            _gateSeconds = Math.Max(0.0, gateSeconds);
        }

        /// <summary>Now.</summary>
        public OpeningStage Stage { get; private set; } = OpeningStage.FadeIn;
        /// <summary>True until the opening is over.</summary>
        public bool LocksControls => Stage != OpeningStage.Done;

        /// <summary>Darkness at <paramref name="now"/>: 1 before the first step, 0 once light.</summary>
        public float Darkness(double now)
        {
            if (Stage != OpeningStage.FadeIn) return 0f;
            if (double.IsNaN(_since) || _fadeSeconds <= 0.0) return 1f;
            return (float)Math.Max(0.0, Math.Min(1.0, 1.0 - (now - _since) / _fadeSeconds));
        }

        /// <summary>
        /// One step. The first one starts the fade. <paramref name="talking"/>: the lines are still up (read only while
        /// <see cref="OpeningStage.Talking"/>). Returns true when the stage changed: play the lines on Talking, open the
        /// gate on GateOpen.
        /// </summary>
        public bool Step(double now, bool talking)
        {
            if (double.IsNaN(_since)) _since = now;
            switch (Stage)
            {
                case OpeningStage.FadeIn when now - _since >= _fadeSeconds: return Enter(OpeningStage.Talking, now);
                case OpeningStage.Talking when !talking: return Enter(OpeningStage.GateOpen, now);
                case OpeningStage.GateOpen when now - _since >= _gateSeconds: return Enter(OpeningStage.Done, now);
                default: return false;
            }
        }

        private bool Enter(OpeningStage stage, double now)
        {
            Stage = stage;
            _since = now;
            return true;
        }
    }
}
