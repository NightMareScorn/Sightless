using System.Collections.Generic;
using NUnit.Framework;
using Sightless.Audio;
using Sightless.Dialogue;

namespace Sightless.Tests.Dialogue
{
    /// <summary>
    /// DEV-06 spec B: 40 characters/s; a blip every 2 counted characters, rounded up ("Saber!" = 3 at TALK, 1 at CALL);
    /// pitch within ±5 % of the speaker's base (Elder 0.8, Master 1.0); variants a / b never twice in a row.
    /// </summary>
    public class TypewriterBlipTests
    {
        private const double T = 50.0;

        [Test]
        public void Typewriter_40CharactersPerSecond()
        {
            var t = new Typewriter();
            t.Start(49, T, 40f);
            Assert.AreEqual(0, t.VisibleCount(T));
            Assert.AreEqual(0, t.VisibleCount(T + 0.024));
            Assert.AreEqual(1, t.VisibleCount(T + 0.025));
            Assert.AreEqual(40, t.VisibleCount(T + 1.0));
            Assert.AreEqual(49, t.VisibleCount(T + 1.225));
            Assert.AreEqual(49, t.VisibleCount(T + 10.0));
            Assert.AreEqual(T + 49 / 40.0, t.CompletedAt, 1e-9);
        }

        [Test]
        public void Typewriter_RevealAll_ShowsEverythingFromThen()
        {
            var t = new Typewriter();
            t.Start(49, T, 40f);
            t.RevealAll(T + 0.2);
            Assert.IsTrue(t.IsComplete(T + 0.2));
            Assert.AreEqual(T + 0.2, t.CompletedAt, 1e-9);
            Assert.IsTrue(t.WasRevealed);
        }

        [TestCase("Saber!", 3)]
        [TestCase("Spear!", 3)]
        [TestCase("Up! Again.", 4)]
        [TestCase("That flute… The Sect Leader is here.", 14)]
        [TestCase("Darts — from above, left!", 9)]
        [TestCase("", 0)]
        public void BlipCount_HalfOfCountedCharactersRoundedUp(string text, int expected)
        {
            Assert.AreEqual(expected, BlipRule.Count(text, 2));
        }

        [Test]
        public void BlipCounter_TypedSaber_ThreeBlipsOnCharacters135()
        {
            const string text = "Saber!";
            var counter = new BlipCounter { CharactersPerBlip = 2 };
            var t = new Typewriter();
            t.Start(text.Length, T, 40f);
            var blipAt = new List<int>();
            for (int frame = 0; frame <= 60; frame++)
            {
                double now = T + frame / 240.0; // 240 fps: one character at most per frame
                int visible = t.VisibleCount(now);
                if (counter.Advance(BlipRule.CountedIn(text, visible)) > 0) blipAt.Add(visible);
            }
            CollectionAssert.AreEqual(new[] { 1, 3, 5 }, blipAt);
            Assert.AreEqual(3, counter.Played);
        }

        [Test]
        public void BlipCounter_ManyCharactersInOneFrame_OneBlip()
        {
            var counter = new BlipCounter { CharactersPerBlip = 2 };
            Assert.AreEqual(1, counter.Advance(9));
            Assert.AreEqual(0, counter.Advance(9));
            Assert.AreEqual(0, counter.Advance(10));
            Assert.AreEqual(1, counter.Advance(11));
        }

        [Test]
        public void BlipCounter_Stopped_NoMoreBlips()
        {
            var counter = new BlipCounter { CharactersPerBlip = 2 };
            counter.Advance(1);
            counter.Stop();
            Assert.AreEqual(0, counter.Advance(20));
        }

        [Test]
        public void CallChannel_SaberIsOneBlip()
        {
            var call = new CallChannel();
            Assert.AreEqual(1, call.Show(new DialogueLine("P2-03", DialogueSpeakerId.Elder, DialogueMode.Call, "Saber!", false), T));
        }

        [TestCase(0.8f)]
        [TestCase(1.0f)]
        public void Pitch_WithinFivePercentOfBase(float basePitch)
        {
            for (int i = 0; i <= 100; i++)
            {
                float p = BlipRule.Pitch(basePitch, 0.05f, i / 100f);
                Assert.That(p, Is.InRange(basePitch * 0.95f - 1e-6f, basePitch * 1.05f + 1e-6f));
            }
            Assert.AreEqual(basePitch * 0.95f, BlipRule.Pitch(basePitch, 0.05f, 0f), 1e-6f);
            Assert.AreEqual(basePitch * 1.05f, BlipRule.Pitch(basePitch, 0.05f, 1f), 1e-6f);
            Assert.AreEqual(basePitch, BlipRule.Pitch(basePitch, 0.05f, 0.5f), 1e-6f);
            Assert.AreEqual(basePitch * 1.05f, BlipRule.Pitch(basePitch, 0.05f, 7f), 1e-6f);
        }

        [Test]
        public void Variants_AB_NeverTwiceInARow()
        {
            var clips = new[] { "a", "b" };
            int last = -1;
            string previous = null;
            for (int i = 0; i < 50; i++)
            {
                string pick = VariantPicker.Pick(clips, ref last, (i * 37 % 100) / 100f);
                Assert.AreNotEqual(previous, pick);
                previous = pick;
            }
        }
    }
}
