using NUnit.Framework;
using Sightless.World;

namespace Sightless.Tests.World
{
    /// <summary>DEV-14 (GDD 2.7, 5.3, 5.4): what the dream loop remembers within a loop and across loops.</summary>
    public class DreamLoopStateTests
    {
        [Test]
        public void NewLoop_OnlyTheAshShrineIsTouched()
        {
            var s = new DreamLoopState("ash");

            Assert.IsTrue(s.IsShrineTouched("ash"));
            Assert.AreEqual(1, s.TouchedShrines.Count);
            Assert.AreEqual(0, s.WakeCount);
        }

        [Test]
        public void TouchShrine_IsTrueOnlyTheFirstTimeInALoop()
        {
            var s = new DreamLoopState("ash");

            Assert.IsTrue(s.TouchShrine("courtyard"));
            Assert.IsFalse(s.TouchShrine("courtyard"));
            Assert.IsFalse(s.TouchShrine("ash"), "the Ash Shrine is always touched");
        }

        [Test]
        public void Wake_ForgetsShrinesButTheAshShrine_KeepsDoorsAndTeapots()
        {
            var s = new DreamLoopState("ash");
            s.TouchShrine("courtyard");
            s.TouchShrine("gate");
            s.OpenDoor("door_r4_r11");
            s.TakeTeapot("teapot_r7");

            s.Wake();

            Assert.IsTrue(s.IsShrineTouched("ash"));
            Assert.IsFalse(s.IsShrineTouched("courtyard"));
            Assert.IsFalse(s.IsShrineTouched("gate"));
            Assert.IsTrue(s.IsDoorOpen("door_r4_r11"));
            Assert.IsTrue(s.IsTeapotTaken("teapot_r7"));
            Assert.AreEqual(1, s.WakeCount);
            Assert.IsTrue(s.TouchShrine("courtyard"), "touched again in the new loop");
        }

        [Test]
        public void OpenDoor_And_TakeTeapot_AreTrueOnlyOnce()
        {
            var s = new DreamLoopState("ash");

            Assert.IsTrue(s.OpenDoor("d"));
            Assert.IsFalse(s.OpenDoor("d"));
            Assert.IsTrue(s.TakeTeapot("t"));
            Assert.IsFalse(s.TakeTeapot("t"));
        }

        [Test]
        public void Wake_RaisesWoke()
        {
            var s = new DreamLoopState("ash");
            int woke = 0;
            s.Woke += () => woke++;

            s.Wake();

            Assert.AreEqual(1, woke);
        }

        [Test]
        public void EmptyIds_AreIgnored()
        {
            var s = new DreamLoopState(null);

            Assert.AreEqual(0, s.TouchedShrines.Count);
            Assert.IsFalse(s.TouchShrine(""));
            Assert.IsFalse(s.OpenDoor(null));
            Assert.IsFalse(s.TakeTeapot(""));
        }
    }
}
