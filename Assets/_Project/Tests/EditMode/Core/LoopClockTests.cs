using NUnit.Framework;
using Sightless.Core;

namespace Sightless.Tests.Core
{
    /// <summary>
    /// ART-05 playtest: a loop (idle, walk, talk) starts from frame 0 when it comes back after more than the hold
    /// (0.15 s); switched off for a shorter time it keeps its phase, so a flicker does not restart the walk every frame.
    /// </summary>
    public class LoopClockTests
    {
        private const double HOLD = 0.15;
        private const int IDLE = 0, WALK = 1;

        [Test]
        public void ShownEveryFrame_StartStaysPut()
        {
            var clock = new LoopClock(2, HOLD);

            double start = clock.StartOf(WALK, 1.0);
            for (double t = 1.0; t < 2.0; t += 1 / 60.0) Assert.AreEqual(start, clock.StartOf(WALK, t));
            Assert.AreEqual(1.0, start);
        }

        [Test]
        public void OffLessThanTheHold_KeepsItsPhase()
        {
            var clock = new LoopClock(2, HOLD);
            clock.StartOf(WALK, 1.0);
            clock.StartOf(WALK, 1.1);

            clock.StartOf(IDLE, 1.12);

            Assert.AreEqual(1.0, clock.StartOf(WALK, 1.1 + HOLD - 0.01));
        }

        [Test]
        public void OffLongerThanTheHold_StartsAgain()
        {
            var clock = new LoopClock(2, HOLD);
            clock.StartOf(WALK, 1.0);

            Assert.AreEqual(1.5, clock.StartOf(WALK, 1.5));
        }

        [Test]
        public void Reset_StartsAgain()
        {
            var clock = new LoopClock(2, HOLD);
            clock.StartOf(WALK, 1.0);

            clock.Reset();

            Assert.AreEqual(1.01, clock.StartOf(WALK, 1.01));
        }
    }
}
