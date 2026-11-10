using NUnit.Framework;
using Sightless.Input;

namespace Sightless.Tests.Input
{
    /// <summary>DEV-04 / draft GD-06: stick counts as Down only when y ≤ −0.6 and |y| &gt; |x|.</summary>
    public class DownInputRuleTests
    {
        private const float THRESHOLD = DownInputRule.DEFAULT_THRESHOLD;

        [Test]
        public void IsDown_StraightDown_True()
        {
            Assert.IsTrue(DownInputRule.IsDown(0f, -1f, THRESHOLD));
        }

        [Test]
        public void IsDown_ExactlyAtThreshold_True()
        {
            Assert.IsTrue(DownInputRule.IsDown(0f, -0.6f, THRESHOLD));
        }

        [Test]
        public void IsDown_AboveThreshold_False()
        {
            Assert.IsFalse(DownInputRule.IsDown(0f, -0.59f, THRESHOLD));
        }

        [Test]
        public void IsDown_DiagonalRun_False()
        {
            Assert.IsFalse(DownInputRule.IsDown(0.7071f, -0.7071f, THRESHOLD));
        }

        [Test]
        public void IsDown_MostlyDownWithSomeX_True()
        {
            Assert.IsTrue(DownInputRule.IsDown(-0.4f, -0.8f, THRESHOLD));
        }

        [Test]
        public void IsDown_Up_False()
        {
            Assert.IsFalse(DownInputRule.IsDown(0f, 1f, THRESHOLD));
        }
    }
}
