using NUnit.Framework;
using Sightless.CameraRig;

namespace Sightless.Tests.CameraRig
{
    /// <summary>GDD 2.10: look down 3 u while falling more than 0.5 u below the ground last stood on.</summary>
    public class FallLookDownTests
    {
        private const float MAX = 3f;
        private const float TRIGGER = 0.5f;
        private const float FALL = -10f;
        private const float RISE = 8f;
        private const float PLATFORM = 7.5f;

        private FallLookDown _look;

        [SetUp]
        public void SetUp()
        {
            _look = new FallLookDown();
            _look.Step(PLATFORM, grounded: true, 0f, MAX, TRIGGER); // standing on the 7.5 u platform
        }

        [Test]
        public void JumpOnFlatGround_NoLookDown()
        {
            Assert.AreEqual(0f, _look.Step(PLATFORM + 3.5f, false, 0f, MAX, TRIGGER));   // apex
            Assert.AreEqual(0f, _look.Step(PLATFORM + 0.1f, false, FALL, MAX, TRIGGER)); // coming back down
        }

        [Test]
        public void FallingPastTheTrigger_LooksDown()
        {
            Assert.AreEqual(-MAX, _look.Step(PLATFORM - TRIGGER - 0.01f, false, FALL, MAX, TRIGGER));
        }

        [Test]
        public void FallingExactlyAtTheTrigger_NoLookDown()
        {
            Assert.AreEqual(0f, _look.Step(PLATFORM - TRIGGER, false, FALL, MAX, TRIGGER));
        }

        [Test]
        public void RisingBelowTheLastGround_NoLookDown()
        {
            // Air-jumping back up while below the platform: not falling.
            Assert.AreEqual(0f, _look.Step(PLATFORM - 2f, false, RISE, MAX, TRIGGER));
        }

        [Test]
        public void Landing_EndsLookDown_AndMovesTheReferenceGround()
        {
            _look.Step(PLATFORM - 3f, false, FALL, MAX, TRIGGER);

            Assert.AreEqual(0f, _look.Step(0f, grounded: true, 0f, MAX, TRIGGER));
            Assert.AreEqual(0f, _look.Step(1f, false, FALL, MAX, TRIGGER), "a jump from the new ground");
        }

        [Test]
        public void Reset_ForgetsTheOldGround()
        {
            _look.Reset(0f); // camera cut after a teleport to the floor

            Assert.AreEqual(0f, _look.Step(-0.2f, false, FALL, MAX, TRIGGER));
        }
    }
}
