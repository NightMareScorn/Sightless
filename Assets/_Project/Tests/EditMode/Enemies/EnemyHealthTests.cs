using System;
using NUnit.Framework;
using Sightless.Enemies;

namespace Sightless.Tests.Enemies
{
    /// <summary>DEV-07: enemy health (GDD 5.6) clamps at 0 and dies once.</summary>
    public class EnemyHealthTests
    {
        private const int SABER_HEALTH = 40;

        [Test]
        public void TakeDamage_RemovesHealth_AndReturnsTheAmount()
        {
            var health = new EnemyHealth(SABER_HEALTH);
            Assert.AreEqual(10, health.TakeDamage(10));
            Assert.AreEqual(30, health.Current);
            Assert.IsFalse(health.IsDead);
        }

        [Test]
        public void TakeDamage_ClampsAtZero_AndReturnsOnlyWhatWasLeft()
        {
            var health = new EnemyHealth(SABER_HEALTH);
            health.TakeDamage(35);
            Assert.AreEqual(5, health.TakeDamage(10));
            Assert.AreEqual(0, health.Current);
            Assert.IsTrue(health.IsDead);
        }

        [Test]
        public void Died_IsRaisedExactlyOnce()
        {
            var health = new EnemyHealth(SABER_HEALTH);
            int deaths = 0;
            health.Died += () => deaths++;

            health.TakeDamage(SABER_HEALTH);
            health.TakeDamage(10);

            Assert.AreEqual(1, deaths);
            Assert.AreEqual(0, health.TakeDamage(10), "no damage once dead");
        }

        [TestCase(0)]
        [TestCase(-5)]
        public void TakeDamage_OfNothing_ChangesNothing(int amount)
        {
            var health = new EnemyHealth(SABER_HEALTH);
            Assert.AreEqual(0, health.TakeDamage(amount));
            Assert.AreEqual(SABER_HEALTH, health.Current);
        }

        [Test]
        public void Reset_RefillsAndCanDieAgain()
        {
            var health = new EnemyHealth(SABER_HEALTH);
            int deaths = 0;
            health.Died += () => deaths++;
            health.TakeDamage(SABER_HEALTH);

            health.Reset();
            Assert.AreEqual(SABER_HEALTH, health.Current);
            health.TakeDamage(SABER_HEALTH);
            Assert.AreEqual(2, deaths);
        }

        [Test]
        public void Constructor_RejectsNonPositiveMax()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new EnemyHealth(0));
        }
    }
}
