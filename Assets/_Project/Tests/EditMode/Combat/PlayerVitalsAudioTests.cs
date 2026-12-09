using System.Collections.Generic;
using NUnit.Framework;
using Sightless.Audio;
using Sightless.Player;

namespace Sightless.Tests.Combat
{
    /// <summary>
    /// DEV-08 spec C (GDD 2.6, 3.4): the heartbeat beats every 0.8 s while health is at or under 20% and stops above it or at
    /// death; a Tea press plays the drink sound, plus the empty flask on the last charge, or "no" when it did nothing.
    /// </summary>
    public class PlayerVitalsAudioTests
    {
        private const double T = 30.0;
        private const double INTERVAL = 0.8;
        private const double AHEAD = 0.1;
        private const double EPS = 1e-9;

        [TestCase(20, true)]
        [TestCase(1, true)]
        [TestCase(21, false)]
        [TestCase(0, false)]
        public void ShouldBeat_AtOrUnderTwentyPercent(int health, bool expected)
        {
            Assert.AreEqual(expected, HeartbeatModel.ShouldBeat(health, 100, 0.2f, alive: true));
        }

        [Test]
        public void ShouldBeat_NotWhenDead()
        {
            Assert.IsFalse(HeartbeatModel.ShouldBeat(10, 100, 0.2f, alive: false));
        }

        [Test]
        public void Beats_AtOnce_ThenEveryInterval()
        {
            var h = new HeartbeatModel(INTERVAL);
            var beats = new List<double>();

            for (double t = T; t < T + 2.0; t += 1.0 / 60.0)
                if (h.TryNextBeat(t, true, AHEAD, out double beat)) beats.Add(beat);

            Assert.AreEqual(3, beats.Count);
            Assert.AreEqual(T, beats[0], EPS);
            Assert.AreEqual(T + INTERVAL, beats[1], EPS);
            Assert.AreEqual(T + 2 * INTERVAL, beats[2], EPS);
        }

        [Test]
        public void Stops_WhenHealthGoesAboveTheThreshold_AndStartsAgainAtOnce()
        {
            var h = new HeartbeatModel(INTERVAL);
            h.TryNextBeat(T, true, AHEAD, out _);

            Assert.IsFalse(h.TryNextBeat(T + 0.8, false, AHEAD, out _));
            Assert.IsFalse(h.IsBeating);
            Assert.IsTrue(h.TryNextBeat(T + 1.0, true, AHEAD, out double again));
            Assert.AreEqual(T + 1.0, again, EPS);
        }

        [Test]
        public void Drank_PlaysTheDrink()
        {
            var sounds = new List<PlayerSound>();
            PlayerVitalsAudio.SoundsFor(DrinkOutcome.Drank, sounds);

            CollectionAssert.AreEqual(new[] { PlayerSound.TeaDrink }, sounds);
        }

        [Test]
        public void DrankLast_PlaysTheDrinkAndTheEmptyFlask()
        {
            var sounds = new List<PlayerSound>();
            PlayerVitalsAudio.SoundsFor(DrinkOutcome.DrankLast, sounds);

            CollectionAssert.AreEqual(new[] { PlayerSound.TeaDrink, PlayerSound.FlaskEmpty }, sounds);
        }

        [TestCase(DrinkOutcome.DeniedFullHealth)]
        [TestCase(DrinkOutcome.DeniedNoCharges)]
        [TestCase(DrinkOutcome.DeniedStillHealing)]
        [TestCase(DrinkOutcome.DeniedBusy)]
        public void Denied_PlaysNo(DrinkOutcome outcome)
        {
            var sounds = new List<PlayerSound>();
            PlayerVitalsAudio.SoundsFor(outcome, sounds);

            CollectionAssert.AreEqual(new[] { PlayerSound.TeaDenied }, sounds);
        }
    }
}
