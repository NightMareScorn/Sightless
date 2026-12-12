using NUnit.Framework;
using Sightless.Core;

namespace Sightless.Tests.Core
{
    /// <summary>ART-05: <see cref="SpriteFrameLoop.FrameAt"/>, the frame shown at a time for a looping or one-shot strip.</summary>
    public class SpriteFrameLoopTests
    {
        private const float FPS = 8f;          // fire / embers (art bible §8)
        private const int COUNT = 4;
        private const float FRAME = 1f / FPS;

        [Test]
        public void FrameAt_Looping_StepsEveryFrameAndWraps()
        {
            Assert.AreEqual(0, SpriteFrameLoop.FrameAt(0f, FPS, COUNT, 0, true));
            Assert.AreEqual(1, SpriteFrameLoop.FrameAt(FRAME * 1.5f, FPS, COUNT, 0, true));
            Assert.AreEqual(3, SpriteFrameLoop.FrameAt(FRAME * 3.5f, FPS, COUNT, 0, true));
            Assert.AreEqual(0, SpriteFrameLoop.FrameAt(FRAME * 4.5f, FPS, COUNT, 0, true));
        }

        [Test]
        public void FrameAt_StartFrame_OffsetsTheLoop()
        {
            Assert.AreEqual(2, SpriteFrameLoop.FrameAt(0f, FPS, COUNT, 2, true));
            Assert.AreEqual(0, SpriteFrameLoop.FrameAt(FRAME * 2.5f, FPS, COUNT, 2, true));
            Assert.AreEqual(1, SpriteFrameLoop.FrameAt(0f, FPS, COUNT, 5, true)); // start beyond the strip wraps
        }

        [Test]
        public void FrameAt_OneShot_PlaysEachFrameOnceThenEnds()
        {
            Assert.AreEqual(0, SpriteFrameLoop.FrameAt(0f, FPS, COUNT, 0, false));
            Assert.AreEqual(3, SpriteFrameLoop.FrameAt(FRAME * 3.5f, FPS, COUNT, 0, false));
            Assert.AreEqual(-1, SpriteFrameLoop.FrameAt(FRAME * 4f, FPS, COUNT, 0, false));
            Assert.AreEqual(-1, SpriteFrameLoop.FrameAt(10f, FPS, COUNT, 0, false));
        }

        [Test]
        public void FrameAt_EmptyStripOrNegativeTime_IsSafe()
        {
            Assert.AreEqual(-1, SpriteFrameLoop.FrameAt(1f, FPS, 0, 0, true));
            Assert.AreEqual(0, SpriteFrameLoop.FrameAt(-1f, FPS, COUNT, 0, true));
        }
    }
}
