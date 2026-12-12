using NUnit.Framework;
using Sightless.Prologue;

namespace Sightless.Tests.Prologue
{
    /// <summary>
    /// ART-05: <see cref="ElderAnimationModel"/>. Fall plays once and holds the last frame, never flipped (head to the
    /// left as drawn); Pushed holds its last frame for the push time and faces away from the push; Walk while moving, Talk
    /// while an Elder line is up, otherwise Idle.
    /// </summary>
    public class ElderAnimationModelTests
    {
        private static readonly double NEG = double.NegativeInfinity;
        private const double PUSH_SECONDS = 0.6;

        private static ElderClipLengths Clips() => new ElderClipLengths
        {
            Idle = 4 / 6.0, Talk = 2 / 6.0, Walk = 6 / 10.0, Pushed = 2 / 8.0, Fall = 4 / 8.0,
        };

        private static ElderPose At(double now, double fallenAt = double.NegativeInfinity,
            double pushedAt = double.NegativeInfinity, int pushDirection = -1, bool moving = false, bool talking = false,
            int facing = 1) =>
            ElderAnimationModel.Evaluate(now, fallenAt, pushedAt, PUSH_SECONDS, pushDirection, moving, talking, facing, 0.0,
                Clips());

        [Test]
        public void Evaluate_Fall_PlaysOnceAndHoldsLastFrame()
        {
            Assert.AreEqual(0f, At(5.0, fallenAt: 5.0).Normalized, 1e-6f);
            ElderPose lying = At(9.0, fallenAt: 5.0);
            Assert.AreEqual(ElderAnim.Fall, lying.State);
            Assert.AreEqual(1f, lying.Normalized, 1e-6f);
        }

        [Test]
        public void Evaluate_Fall_IsNeverFlipped()
        {
            Assert.IsFalse(At(5.2, fallenAt: 5.0, facing: -1).FlipX);
        }

        [Test]
        public void Evaluate_Pushed_HoldsForThePushTimeFacingAwayFromThePush()
        {
            ElderPose right = At(2.5, pushedAt: 2.0, pushDirection: 1);
            Assert.AreEqual(ElderAnim.Pushed, right.State);
            Assert.AreEqual(1f, right.Normalized, 1e-6f);
            Assert.IsTrue(right.FlipX, "pushed to the right: faces left");
            Assert.IsFalse(At(2.1, pushedAt: 2.0, pushDirection: -1).FlipX, "pushed to the left: faces right");
            Assert.AreEqual(ElderAnim.Idle, At(2.0 + PUSH_SECONDS + 0.01, pushedAt: 2.0).State);
        }

        [Test]
        public void Evaluate_MovingTalkingIdle_InThatOrder()
        {
            Assert.AreEqual(ElderAnim.Walk, At(1.0, moving: true, talking: true).State);
            Assert.AreEqual(ElderAnim.Talk, At(1.0, talking: true).State);
            Assert.AreEqual(ElderAnim.Idle, At(1.0).State);
            Assert.IsTrue(At(1.0, facing: -1).FlipX);
        }
    }
}
