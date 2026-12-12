using NUnit.Framework;
using Sightless.Core;

namespace Sightless.Tests.Core
{
    /// <summary>ART-05 playtest: a yes (the Elder talking) stays yes for the hold after it was last yes.</summary>
    public class BoolHoldTests
    {
        private const double HOLD = 0.15;

        [Test]
        public void OneFrameGap_StaysYes()
        {
            var talk = new BoolHold(HOLD);
            talk.Sample(1.0, true);

            Assert.IsTrue(talk.Sample(1.0 + 1 / 60.0, false));
        }

        [Test]
        public void LongerThanTheHold_No()
        {
            var talk = new BoolHold(HOLD);
            talk.Sample(1.0, true);

            Assert.IsFalse(talk.Sample(1.0 + HOLD + 0.01, false));
        }

        [Test]
        public void NeverYes_No()
        {
            Assert.IsFalse(new BoolHold(HOLD).Sample(5.0, false));
        }
    }
}
