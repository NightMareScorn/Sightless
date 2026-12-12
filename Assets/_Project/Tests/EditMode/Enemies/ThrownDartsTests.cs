using NUnit.Framework;
using Sightless.Enemies;
using UnityEngine;

namespace Sightless.Tests.Enemies
{
    /// <summary>
    /// ART-05: the volley a Dart Thrower throws at the Disciple is drawn from Tell 2 (the release frame, T − 0.112 s in the
    /// Prologue) to T, on the straight line from the hand to the Disciple; it reaches the Disciple at T and is gone from T
    /// on, whatever the result. Visual only.
    /// </summary>
    public class ThrownDartsTests
    {
        private const double T = 40.0;
        private const double TELL2_OFFSET = 0.112;
        private const double RELEASE = T - TELL2_OFFSET;
        private static readonly Vector2 Hand = new Vector2(10.75f, 0.95f);
        private static readonly Vector2 Disciple = new Vector2(5f, 0.8f);

        [Test]
        public void BeforeTell2_NotShown()
        {
            Assert.IsFalse(DartThrower.ThrownDartsAt(RELEASE - 0.001, RELEASE, T, Hand, Disciple, out _));
        }

        [Test]
        public void AtTell2_ShownAtTheHand()
        {
            Assert.IsTrue(DartThrower.ThrownDartsAt(RELEASE, RELEASE, T, Hand, Disciple, out Vector2 at));
            Assert.AreEqual(Hand.x, at.x, 1e-4f);
            Assert.AreEqual(Hand.y, at.y, 1e-4f);
        }

        [Test]
        public void Halfway_ShownHalfwayAlongTheLine()
        {
            Assert.IsTrue(DartThrower.ThrownDartsAt(RELEASE + TELL2_OFFSET / 2, RELEASE, T, Hand, Disciple, out Vector2 at));
            Vector2 mid = (Hand + Disciple) / 2f;
            Assert.AreEqual(mid.x, at.x, 1e-3f);
            Assert.AreEqual(mid.y, at.y, 1e-3f);
        }

        [Test]
        public void JustBeforeT_AtTheDisciple()
        {
            Assert.IsTrue(DartThrower.ThrownDartsAt(T - 1e-6, RELEASE, T, Hand, Disciple, out Vector2 at));
            Assert.AreEqual(Disciple.x, at.x, 1e-3f);
            Assert.AreEqual(Disciple.y, at.y, 1e-3f);
        }

        [TestCase(0.0)]
        [TestCase(0.016)]
        [TestCase(1.0)]
        public void FromT_NotShown(double after)
        {
            Assert.IsFalse(DartThrower.ThrownDartsAt(T + after, RELEASE, T, Hand, Disciple, out _));
        }

        [Test]
        public void ThrownLeft_FliesLeft()
        {
            Assert.IsTrue(DartThrower.FliesLeft(Hand, Disciple));
            Assert.IsFalse(DartThrower.FliesLeft(Disciple, Hand));
        }
    }
}
