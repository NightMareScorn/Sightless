using NUnit.Framework;
using Sightless.UI;

namespace Sightless.Tests.UI
{
    /// <summary>DEV-08 spec C (GDD 2.6; art bible §7): the health bar in whole HUD pixels, its 5 marks, Danger at ≤ 20%, Tea label.</summary>
    public class HealthBarLayoutTests
    {
        private const int MAX = 100;
        private const int WIDTH = 100;
        private const float LOW = 0.2f;

        [Test]
        public void HealthPart_IsAsWideAsTheHealth()
        {
            HealthBarFrame f = HealthBarLayout.Compute(60, 0, MAX, WIDTH, LOW);

            Assert.AreEqual(60, f.HealthPx);
            Assert.AreEqual(0, f.OrangePx);
            Assert.IsFalse(f.Low);
        }

        [Test]
        public void HealthPart_RoundsDownToWholePixels()
        {
            Assert.AreEqual(30, HealthBarLayout.Compute(61, 0, MAX, 50, LOW).HealthPx);
        }

        [TestCase(20, true)]
        [TestCase(1, true)]
        [TestCase(21, false)]
        [TestCase(0, false)]
        public void Low_AtOrUnderTwentyPercent(int health, bool low)
        {
            Assert.AreEqual(low, HealthBarLayout.Compute(health, 0, MAX, WIDTH, LOW).Low);
        }

        [Test]
        public void OrangePart_FollowsTheHealth_NeverPastTheBar()
        {
            HealthBarFrame f = HealthBarLayout.Compute(70, 40, MAX, WIDTH, LOW);

            Assert.AreEqual(70, f.HealthPx);
            Assert.AreEqual(30, f.OrangePx);
        }

        [Test]
        public void Marks_SplitTheBarInFive()
        {
            int[] xs = new int[4];
            for (int i = 1; i <= 4; i++) xs[i - 1] = HealthBarLayout.MarkX(i, 5, WIDTH);

            CollectionAssert.AreEqual(new[] { 20, 40, 60, 80 }, xs);
        }

        [TestCase(640, 360, 1)]
        [TestCase(1920, 1080, 3)]
        [TestCase(2560, 1080, 3)]
        [TestCase(800, 600, 1)]
        [TestCase(320, 200, 1)]
        public void PixelScale_IsAWholeNumberThatFits(int w, int h, int expected)
        {
            Assert.AreEqual(expected, HealthBarLayout.PixelScale(w, h));
        }

        [Test]
        public void TeaLabel_IsTimesN()
        {
            Assert.AreEqual("\u00d7 2", TeaCounterView.Label(2));
        }
    }
}
