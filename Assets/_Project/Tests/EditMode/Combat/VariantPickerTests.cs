using System.Collections.Generic;
using NUnit.Framework;
using Sightless.Audio;

namespace Sightless.Tests.Combat
{
    /// <summary>AUD-02: sound variants are picked at random but never twice in a row.</summary>
    public class VariantPickerTests
    {
        [Test]
        public void NoVariants_ReturnsMinusOne()
        {
            Assert.AreEqual(-1, VariantPicker.Next(0, -1, 0.5f));
        }

        [Test]
        public void OneVariant_AlwaysThatOne()
        {
            Assert.AreEqual(0, VariantPicker.Next(1, -1, 0.9f));
            Assert.AreEqual(0, VariantPicker.Next(1, 0, 0.1f));
        }

        [TestCase(2)]
        [TestCase(3)]
        public void SeveralVariants_NeverRepeatsTheLastOne(int count)
        {
            for (int last = 0; last < count; last++)
            {
                for (int step = 0; step <= 20; step++)
                {
                    int next = VariantPicker.Next(count, last, step / 20f);

                    Assert.AreNotEqual(last, next, $"last {last}, random {step / 20f}");
                    Assert.That(next, Is.InRange(0, count - 1));
                }
            }
        }

        [Test]
        public void NothingPlayedYet_EveryVariantCanComeFirst()
        {
            var seen = new HashSet<int>();

            for (int step = 0; step < 30; step++) seen.Add(VariantPicker.Next(3, -1, step / 30f));

            Assert.AreEqual(3, seen.Count);
        }

        [Test]
        public void ThreeVariants_BothOthersCanFollow()
        {
            var seen = new HashSet<int>();

            for (int step = 0; step < 20; step++) seen.Add(VariantPicker.Next(3, 1, step / 20f));

            CollectionAssert.AreEquivalent(new[] { 0, 2 }, seen);
        }

        [Test]
        public void Pick_ReturnsTheItemAndRemembersIt()
        {
            var items = new List<string> { "a", "b" };
            int last = 0;

            string picked = VariantPicker.Pick(items, ref last, 0.3f);

            Assert.AreEqual("b", picked);
            Assert.AreEqual(1, last);
        }

        [Test]
        public void Pick_EmptyList_ReturnsDefaultAndKeepsLast()
        {
            int last = -1;

            string picked = VariantPicker.Pick(new List<string>(), ref last, 0.3f);

            Assert.IsNull(picked);
            Assert.AreEqual(-1, last);
        }
    }
}
