using System.Collections.Generic;

namespace Sightless.Enemies
{
    /// <summary>One volley of reflected darts arriving at its thrower.</summary>
    public readonly struct DartArrival
    {
        /// <summary>When the darts arrive (game clock).</summary>
        public readonly double Time;
        /// <summary>True for the darts of the last throw of the combo: their arrival also staggers the thrower.</summary>
        public readonly bool LastThrow;

        /// <summary>Creates an arrival.</summary>
        public DartArrival(double time, bool lastThrow)
        {
            Time = time;
            LastThrow = lastThrow;
        }
    }

    /// <summary>
    /// Every volley a Dart Thrower has had sent back at it and not yet received (DEV-28, GDD 2.4, 5.6). Each Perfect Parry
    /// reflects the volley of that throw (its own <see cref="DartReturnFlight"/>): 15 damage when it arrives; only the darts
    /// of the last throw of the combo add the Stagger. Throws are 0.6 s apart and a flight lasts at most ~0.43 s (10 u at
    /// 30 u/s plus 0.1 s), but flights may overlap and each arrives on its own. Plain C# on the game clock.
    /// </summary>
    public sealed class DartReflections
    {
        private readonly List<(DartReturnFlight flight, bool lastThrow)> _flights =
            new List<(DartReturnFlight, bool)>();

        /// <summary>Creates the model.</summary>
        /// <param name="speed">Flight speed (u/s). GDD: 30.</param>
        /// <param name="launchDelaySeconds">Perfect to launch (s).</param>
        public DartReflections(double speed, double launchDelaySeconds)
        {
            Speed = speed;
            LaunchDelaySeconds = launchDelaySeconds;
        }

        /// <summary>Flight speed (u/s).</summary>
        public double Speed { get; }
        /// <summary>Perfect to launch (s).</summary>
        public double LaunchDelaySeconds { get; }

        /// <summary>True while any reflected volley is still on its way.</summary>
        public bool IsActive
        {
            get
            {
                foreach ((DartReturnFlight f, bool _) in _flights)
                    if (f.IsActive) return true;
                return false;
            }
        }

        /// <summary>Volleys on their way.</summary>
        public int Count => _flights.Count;

        /// <summary>The most recent volley on its way, or null (the drawn darts follow it).</summary>
        public DartReturnFlight Latest
        {
            get
            {
                for (int i = _flights.Count - 1; i >= 0; i--)
                    if (_flights[i].flight.IsActive) return _flights[i].flight;
                return null;
            }
        }

        /// <summary>
        /// A Perfect at <paramref name="perfectTime"/> sends the volley back from <paramref name="distance"/> u away.
        /// <paramref name="lastThrow"/>: the last throw of the combo. Returns its flight.
        /// </summary>
        public DartReturnFlight Reflect(double perfectTime, double distance, bool lastThrow)
        {
            var flight = new DartReturnFlight(Speed, LaunchDelaySeconds);
            flight.Start(perfectTime, distance);
            _flights.Add((flight, lastThrow));
            return flight;
        }

        /// <summary>
        /// Advances every flight to <paramref name="now"/>; adds the volleys that arrived to <paramref name="arrived"/>
        /// (earliest first) and forgets them. Returns true when one launched in this tick (start the drawn darts).
        /// </summary>
        public bool Tick(double now, List<DartArrival> arrived)
        {
            bool launched = false;
            for (int i = 0; i < _flights.Count; i++)
            {
                (DartReturnFlight f, bool last) = _flights[i];
                DartFlightEvent e = f.Tick(now);
                if (e == DartFlightEvent.Launched) launched = true;
                else if (e == DartFlightEvent.Arrived) arrived?.Add(new DartArrival(f.ArrivalTime, last));
            }
            _flights.RemoveAll(x => !x.flight.IsActive);
            arrived?.Sort((a, b) => a.Time.CompareTo(b.Time));
            return launched;
        }

        /// <summary>Stops every flight: none arrives (thrower dead or despawned).</summary>
        public void CancelAll()
        {
            foreach ((DartReturnFlight f, bool _) in _flights) f.Cancel();
            _flights.Clear();
        }
    }
}
