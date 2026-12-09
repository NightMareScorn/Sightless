using NUnit.Framework;
using Sightless.Enemies;

namespace Sightless.Tests.Enemies
{
    /// <summary>
    /// DEV-07 spec E: after a Perfect Strike the darts fly back at 30 u/s (time = distance / 30, measured when
    /// the Perfect lands, user decision Q10), leave 0.1 s after the Perfect (Q9), and only on arrival does the
    /// thrower take 15 damage and stagger. A cancelled flight (thrower dead) never arrives.
    /// </summary>
    public class DartReturnFlightTests
    {
        private const double SPEED = 30.0;
        private const double DELAY = 0.1;
        private const double T0 = 20.0;
        private const double EPS = 1e-9;
        private const int RETURN_DAMAGE = 15;
        private const int THROWER_HEALTH = 25;

        private DartReturnFlight _flight;

        [SetUp]
        public void SetUp() => _flight = new DartReturnFlight(SPEED, DELAY);

        [TestCase(6.0, 0.2)]                 // nearest throw (GDD 5.6: 6-10 u)
        [TestCase(10.0, 0.33333333333)]      // farthest throw
        public void FlightTime_IsDistanceOver30(double distance, double seconds)
        {
            _flight.Start(T0, distance);

            Assert.AreEqual(seconds, _flight.FlightSeconds, 1e-6);
            Assert.AreEqual(T0 + DELAY, _flight.LaunchTime, EPS);
            Assert.AreEqual(T0 + DELAY + seconds, _flight.ArrivalTime, 1e-6);
        }

        [Test]
        public void Tick_LaunchesThenArrivesOnce_NeverEarly()
        {
            _flight.Start(T0, 9.0); // 0.3 s

            Assert.AreEqual(DartFlightEvent.None, _flight.Tick(T0 + DELAY - 0.001));
            Assert.AreEqual(DartFlightEvent.Launched, _flight.Tick(T0 + DELAY));
            Assert.AreEqual(DartFlightEvent.None, _flight.Tick(T0 + DELAY + 0.299));
            Assert.AreEqual(DartFlightEvent.Arrived, _flight.Tick(T0 + DELAY + 0.3));
            Assert.AreEqual(DartFlightEvent.None, _flight.Tick(T0 + 5.0));
            Assert.IsFalse(_flight.IsActive);
        }

        [Test]
        public void LongFrame_OverTheWholeFlight_StillArrivesOnce()
        {
            _flight.Start(T0, 8.0); // the sandbox distance
            Assert.AreEqual(DartFlightEvent.Arrived, _flight.Tick(T0 + 1.0));
            Assert.AreEqual(DartFlightEvent.None, _flight.Tick(T0 + 1.1));
        }

        [Test]
        public void Cancelled_NeverArrives()
        {
            _flight.Start(T0, 8.0); // the sandbox distance
            _flight.Tick(T0 + 0.2);

            _flight.Cancel();

            Assert.AreEqual(DartFlightEvent.None, _flight.Tick(T0 + 1.0));
        }

        [Test]
        public void Progress_GoesFromZeroAtLaunchToOneAtArrival()
        {
            _flight.Start(T0, 9.0); // 0.3 s
            Assert.AreEqual(0.0, _flight.Progress(T0), EPS);
            Assert.AreEqual(0.5, _flight.Progress(T0 + DELAY + 0.15), 1e-6);
            Assert.AreEqual(1.0, _flight.Progress(T0 + 2.0), EPS);
        }

        [Test]
        public void DamageAndStagger_OnlyWhenTheDartsArrive_TwoPerfectsKill()
        {
            // Arrange: the thrower's state, driven the way DartThrower drives it.
            var health = new EnemyHealth(THROWER_HEALTH);
            var windows = new EnemyVulnerability(DamageWindowSettings.GddDefault);

            for (int perfect = 0; perfect < 2; perfect++)
            {
                double t = T0 + perfect * 5.0;
                _flight.Start(t, 10.0);

                // In flight: nothing yet.
                Assert.AreEqual(DartFlightEvent.Launched, _flight.Tick(t + DELAY + 0.01));
                Assert.AreEqual(THROWER_HEALTH - perfect * RETURN_DAMAGE, health.Current);
                Assert.IsFalse(windows.IsRevealedAt(t + DELAY + 0.01));

                // Arrival: 15 damage, then a Stagger if still alive.
                Assert.AreEqual(DartFlightEvent.Arrived, _flight.Tick(_flight.ArrivalTime));
                health.TakeDamage(RETURN_DAMAGE);
                if (!health.IsDead) windows.OnPerfect(_flight.ArrivalTime, isLastHit: true);
            }

            Assert.IsTrue(health.IsDead);
        }

        [Test]
        public void ReturnPan_SlidesFromTheCentreToTheThrower()
        {
            Assert.AreEqual(0f, DartThrower.ReturnPan(-0.9f, 0.0), 1e-6f);
            Assert.AreEqual(-0.45f, DartThrower.ReturnPan(-0.9f, 0.5), 1e-6f);
            Assert.AreEqual(-0.9f, DartThrower.ReturnPan(-0.9f, 1.0), 1e-6f);
        }
    }
}
