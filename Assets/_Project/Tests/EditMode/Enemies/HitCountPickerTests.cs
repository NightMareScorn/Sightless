using System.Collections.Generic;
using NUnit.Framework;
using Sightless.Enemies;

namespace Sightless.Tests.Enemies
{
    /// <summary>DEV-28 (GDD 3.2, 5.6; user decision 14/12): how many hits each combo has.</summary>
    public class HitCountPickerTests
    {
        private const int COMBOS = 10000;

        [TestCase(1, 3)]
        [TestCase(1, 2)]
        public void RandomPick_StaysInTheRange_AndUsesEveryValue(int min, int max)
        {
            // Arrange
            var picker = new HitCountPicker(min, max, null, 1234);
            var seen = new HashSet<int>();

            // Act
            for (int i = 0; i < COMBOS; i++)
            {
                int hits = picker.Next();
                Assert.That(hits, Is.InRange(min, max));
                seen.Add(hits);
            }

            // Assert
            Assert.AreEqual(max - min + 1, seen.Count);
        }

        [TestCase(1, 3, 7)]
        [TestCase(1, 2, 99)]
        [TestCase(1, 2, -5)]
        public void RandomPick_NeverGivesTheSameNumberThreeTimesInARow(int min, int max, int seed)
        {
            var picker = new HitCountPicker(min, max, null, seed);
            int a = picker.Next(), b = picker.Next();

            for (int i = 0; i < COMBOS; i++)
            {
                int c = picker.Next();
                Assert.IsFalse(a == b && b == c, $"three {c} in a row at combo {i + 2}");
                a = b;
                b = c;
            }
        }

        [Test]
        public void RangeOfOneValue_AlwaysGivesIt()
        {
            var picker = new HitCountPicker(1, 1, null, 3);
            for (int i = 0; i < 10; i++) Assert.AreEqual(1, picker.Next());
        }

        [Test]
        public void Pattern_IsPlayedInOrder_OverAndOver()
        {
            var picker = new HitCountPicker(1, 3, new[] { 1, 2 }, 3);
            var hits = new List<int>();

            for (int i = 0; i < 6; i++) hits.Add(picker.Next());

            CollectionAssert.AreEqual(new[] { 1, 2, 1, 2, 1, 2 }, hits);
        }

        [Test]
        public void SameSeed_GivesTheSameSequence()
        {
            var a = new HitCountPicker(1, 3, null, HitCountPicker.StableSeed("Saber Bandit"));
            var b = new HitCountPicker(1, 3, null, HitCountPicker.StableSeed("Saber Bandit"));
            for (int i = 0; i < 50; i++) Assert.AreEqual(a.Next(), b.Next());
        }

        [Test]
        public void StableSeed_IsFixedForAText_AndDiffersBetweenTexts()
        {
            Assert.AreEqual(HitCountPicker.StableSeed("Bandit left"), HitCountPicker.StableSeed("Bandit left"));
            Assert.AreNotEqual(HitCountPicker.StableSeed("Bandit left"), HitCountPicker.StableSeed("Bandit right"));
            Assert.AreEqual(unchecked((int)2166136261u), HitCountPicker.StableSeed(string.Empty), "FNV-1a offset basis");
        }
    }
}
