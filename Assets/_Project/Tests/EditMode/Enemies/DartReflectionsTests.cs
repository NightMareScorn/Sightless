using System.Collections.Generic;
using NUnit.Framework;
using Sightless.Enemies;

namespace Sightless.Tests.Enemies
{
    /// <summary>DEV-28 (GDD 2.4, 5.6; Q11): each Perfect Parry sends that throw's volley back; only the last throw staggers.</summary>
    public class DartReflectionsTests
    {
        private const double SPEED = 30.0;
        private const double DELAY = 0.1;
        private const double EPS = 1e-9;

        [Test]
        public void EachVolley_ArrivesOnItsOwn_OnlyTheLastThrowIsMarked()
        {
            // Arrange: throws at 10.0, 10.6, 11.2, the thrower 9 u away (flight 0.1 + 0.3 s).
            var model = new DartReflections(SPEED, DELAY);
            model.Reflect(10.0, 9.0, lastThrow: false);
            model.Reflect(10.6, 9.0, lastThrow: false);
            model.Reflect(11.2, 9.0, lastThrow: true);
            var arrived = new List<DartArrival>();

            // Act
            for (double now = 10.0; now < 12.0; now += 1.0 / 60.0) model.Tick(now, arrived);

            // Assert
            Assert.AreEqual(3, arrived.Count);
            Assert.AreEqual(10.4, arrived[0].Time, EPS);
            Assert.AreEqual(11.0, arrived[1].Time, EPS);
            Assert.AreEqual(11.6, arrived[2].Time, EPS);
            Assert.IsFalse(arrived[0].LastThrow);
            Assert.IsFalse(arrived[1].LastThrow);
            Assert.IsTrue(arrived[2].LastThrow);
            Assert.IsFalse(model.IsActive);
        }

        [Test]
        public void OverlappingFlights_BothArrive_InOrder()
        {
            var model = new DartReflections(SPEED, DELAY);
            model.Reflect(10.0, 12.0, lastThrow: false); // arrives 10.5
            model.Reflect(10.2, 3.0, lastThrow: true);   // arrives 10.4
            var arrived = new List<DartArrival>();

            model.Tick(10.6, arrived);

            Assert.AreEqual(2, arrived.Count);
            Assert.AreEqual(10.4, arrived[0].Time, EPS);
            Assert.IsTrue(arrived[0].LastThrow);
            Assert.AreEqual(10.5, arrived[1].Time, EPS);
        }

        [Test]
        public void IsActive_WhileAnyVolleyFlies()
        {
            var model = new DartReflections(SPEED, DELAY);
            model.Reflect(10.0, 9.0, lastThrow: false);
            model.Reflect(10.6, 9.0, lastThrow: true);

            model.Tick(10.5, null);
            Assert.IsTrue(model.IsActive, "the second still flies");
            Assert.AreEqual(1, model.Count);

            model.Tick(11.0, null);
            Assert.IsFalse(model.IsActive);
        }

        [Test]
        public void CancelAll_NothingArrives()
        {
            var model = new DartReflections(SPEED, DELAY);
            model.Reflect(10.0, 9.0, lastThrow: true);
            var arrived = new List<DartArrival>();

            model.CancelAll();
            model.Tick(20.0, arrived);

            Assert.IsEmpty(arrived);
            Assert.IsFalse(model.IsActive);
        }
    }
}
