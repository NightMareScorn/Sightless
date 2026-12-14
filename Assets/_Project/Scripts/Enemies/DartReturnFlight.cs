using System;

namespace Sightless.Enemies
{
    /// <summary>What a <see cref="DartReturnFlight"/> did in one tick.</summary>
    public enum DartFlightEvent
    {
        /// <summary>Nothing new.</summary>
        None = 0,
        /// <summary>The darts left the player and fly back (play <c>sfx_darts_return</c>).</summary>
        Launched = 1,
        /// <summary>The darts reached the thrower (15 damage and a Stagger). Raised once per flight.</summary>
        Arrived = 2,
    }

    /// <summary>
    /// The darts cut back at the Dart Thrower after a Perfect Parry (GDD 2.3, 3.5; DEV-07 spec E, DEV-28). Plain C# on the
    /// dsp timeline: the darts leave <see cref="LaunchDelaySeconds"/> after the Perfect (user decision Q9: 0.1 s,
    /// after the peak of <c>sfx_darts_cut_b</c>) and arrive after distance / speed, the distance being measured
    /// when the Perfect lands (user decision Q10: deterministic even if the thrower moves). Cancel it when the
    /// thrower dies or despawns: a cancelled flight never arrives.
    /// </summary>
    public sealed class DartReturnFlight
    {
        private bool _launchRaised;

        /// <summary>Creates a flight model.</summary>
        /// <param name="speed">Flight speed (u/s). GDD: 30.</param>
        /// <param name="launchDelaySeconds">Perfect to launch (s).</param>
        public DartReturnFlight(double speed, double launchDelaySeconds)
        {
            if (speed <= 0.0) throw new ArgumentOutOfRangeException(nameof(speed));
            Speed = speed;
            LaunchDelaySeconds = Math.Max(0.0, launchDelaySeconds);
        }

        /// <summary>Flight speed (u/s).</summary>
        public double Speed { get; }
        /// <summary>Perfect to launch (s).</summary>
        public double LaunchDelaySeconds { get; }
        /// <summary>True from <see cref="Start"/> until arrival or <see cref="Cancel"/>.</summary>
        public bool IsActive { get; private set; }
        /// <summary>When the darts leave the player.</summary>
        public double LaunchTime { get; private set; } = double.NaN;
        /// <summary>When the darts reach the thrower.</summary>
        public double ArrivalTime { get; private set; } = double.NaN;
        /// <summary>Flight time (s): distance / speed.</summary>
        public double FlightSeconds => ArrivalTime - LaunchTime;

        /// <summary>Flight time for a distance (s).</summary>
        public double FlightSecondsFor(double distance) => Math.Abs(distance) / Speed;

        /// <summary>Starts a flight for a Perfect at <paramref name="perfectTime"/>, thrower <paramref name="distance"/> u away.</summary>
        public void Start(double perfectTime, double distance)
        {
            LaunchTime = perfectTime + LaunchDelaySeconds;
            ArrivalTime = LaunchTime + FlightSecondsFor(distance);
            IsActive = true;
            _launchRaised = false;
        }

        /// <summary>0 before launch, 1 at arrival, linear between.</summary>
        public double Progress(double now)
        {
            if (double.IsNaN(LaunchTime)) return 0.0;
            if (now <= LaunchTime) return 0.0;
            if (now >= ArrivalTime || FlightSeconds <= 0.0) return 1.0;
            return (now - LaunchTime) / FlightSeconds;
        }

        /// <summary>
        /// Advances to <paramref name="now"/>. Returns <see cref="DartFlightEvent.Launched"/> once when the launch
        /// time is reached, then <see cref="DartFlightEvent.Arrived"/> once at the arrival time (a long frame that
        /// covers both returns Arrived; call again for nothing more).
        /// </summary>
        public DartFlightEvent Tick(double now)
        {
            if (!IsActive) return DartFlightEvent.None;
            if (now >= ArrivalTime - 1e-9)
            {
                IsActive = false;
                _launchRaised = true;
                return DartFlightEvent.Arrived;
            }
            if (!_launchRaised && now >= LaunchTime - 1e-9)
            {
                _launchRaised = true;
                return DartFlightEvent.Launched;
            }
            return DartFlightEvent.None;
        }

        /// <summary>Stops the flight: it never arrives (thrower dead or despawned).</summary>
        public void Cancel() => IsActive = false;
    }
}
