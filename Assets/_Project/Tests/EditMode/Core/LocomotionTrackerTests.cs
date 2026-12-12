using NUnit.Framework;
using Sightless.Core;

namespace Sightless.Tests.Core
{
    /// <summary>
    /// ART-05 playtest: the Prologue entrance moves an enemy on the game clock (dsp), which advances in steps of ~10.7 ms
    /// while frames come faster, so the enemy stands still on most frames. Walking must hold through those frames
    /// (0.15 s after the last step), ignore float noise, and not count a teleport.
    /// </summary>
    public class LocomotionTrackerTests
    {
        private const double HOLD = 0.15;
        private const float MIN_STEP = 0.01f;
        private const float MAX_STEP = 1f;
        private const double DSP_STEP = 512.0 / 48000.0; // one audio buffer
        private const double FRAME = 0.004;              // 250 fps: about two frames per dsp step
        private const float SPEED = 6f;                  // PrologueSettings.entrySpeed
        private const float FROM_X = 80f;

        private static LocomotionTracker Make() => new LocomotionTracker(HOLD, MIN_STEP, MAX_STEP);

        private static double DspAt(double realTime) => System.Math.Floor(realTime / DSP_STEP) * DSP_STEP;

        [Test]
        public void DspSteppedEntrance_WalkingOnEveryFrame()
        {
            LocomotionTracker walk = Make();
            walk.Reset(0.0, FROM_X);
            int still = 0, frames = 0;

            for (double t = FRAME; t < 1.0; t += FRAME)
            {
                double now = DspAt(t);
                float x = FROM_X - SPEED * (float)now;
                bool moving = walk.Sample(now, x);
                if (now < DSP_STEP) continue; // not moved yet
                frames++;
                if (!moving) still++;
            }

            Assert.Greater(frames, 200);
            Assert.AreEqual(0, still, "frames shown standing during the entrance");
        }

        [Test]
        public void Stopped_StandsAfterTheHold()
        {
            LocomotionTracker walk = Make();
            walk.Reset(0.0, 0f);
            walk.Sample(0.1, 0.5f);

            Assert.IsTrue(walk.Sample(0.1 + HOLD - 0.01, 0.5f), "still walking within the hold");
            Assert.IsFalse(walk.Sample(0.1 + HOLD + 0.01, 0.5f), "standing after it");
        }

        [Test]
        public void FloatNoise_NotWalking()
        {
            LocomotionTracker walk = Make();
            const float x = 149.9961f;
            float nextUp = System.BitConverter.Int32BitsToSingle(System.BitConverter.SingleToInt32Bits(x) + 1);
            walk.Reset(0.0, x);

            for (int frame = 1; frame < 120; frame++)
                Assert.IsFalse(walk.Sample(frame / 60.0, frame % 2 == 0 ? x : nextUp), $"frame {frame}");
        }

        [Test]
        public void Teleport_NotWalking()
        {
            LocomotionTracker walk = Make();
            walk.Reset(0.0, 10f);

            Assert.IsFalse(walk.Sample(1 / 60.0, 15f), "a reset 5 u away");
            Assert.IsFalse(walk.Sample(2 / 60.0, 15f));
        }

        [Test]
        public void SlowSteps_EachAboveMinStep_Walking()
        {
            LocomotionTracker walk = Make();
            walk.Reset(0.0, 0f);

            Assert.IsFalse(walk.Sample(0.05, 0.005f), "half a min step: not yet");
            Assert.IsTrue(walk.Sample(0.10, 0.011f), "a min step in all");
        }
    }
}
