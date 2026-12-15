using NUnit.Framework;
using Sightless.World;

namespace Sightless.Tests.World
{
    /// <summary>DEV-14 spec B: the Shrine teleport fades 0.3 s to black, cuts, and fades 0.3 s back.</summary>
    public class FadeTimelineTests
    {
        [Test]
        public void Darkness_RisesFallsOverPointThreeEach()
        {
            var f = new FadeTimeline(0.3, 0.3);

            f.Start(10.0);

            Assert.AreEqual(0.5f, f.Darkness(10.15), 1e-4f);
            Assert.AreEqual(1f, f.Darkness(10.3), 1e-4f);
            Assert.AreEqual(0.5f, f.Darkness(10.45), 1e-4f);
            Assert.AreEqual(0f, f.Darkness(10.6), 1e-4f);
        }

        [Test]
        public void Tick_RaisesBlackOnce_ThenDoneOnce()
        {
            var f = new FadeTimeline(0.3, 0.3);
            f.Start(10.0);

            Assert.AreEqual(FadeEvent.None, f.Tick(10.29));
            Assert.AreEqual(FadeEvent.Black, f.Tick(10.3));
            Assert.AreEqual(FadeEvent.None, f.Tick(10.4));
            Assert.AreEqual(FadeEvent.Done, f.Tick(10.6));
            Assert.IsFalse(f.IsRunning);
            Assert.AreEqual(FadeEvent.None, f.Tick(10.7));
        }

        [Test]
        public void ALongFrame_StillCutsBeforeItEnds()
        {
            var f = new FadeTimeline(0.3, 0.3);
            f.Start(10.0);

            Assert.AreEqual(FadeEvent.Black, f.Tick(12.0));
            Assert.AreEqual(FadeEvent.Done, f.Tick(12.0));
        }
    }
}
