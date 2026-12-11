using System.Collections.Generic;
using NUnit.Framework;
using Sightless.Player;

namespace Sightless.Tests.Player
{
    /// <summary>DEV-08 spec A, B (GDD 2.6, 2.9): health, no i-frames after a hit, Tea charges and its heal over time.</summary>
    public class PlayerHealthModelTests
    {
        private const int MAX = 100;
        private const int HIT = 20;
        private const double T = 50.0;
        private const double EPS = 1e-6;

        private static PlayerHealthModel Make(int charges = 2) => new PlayerHealthModel(MAX, charges, TeaSettings.Default);

        [Test]
        public void Damage_TakesTheAmount()
        {
            PlayerHealthModel m = Make();

            int lost = m.Damage(HIT, T);

            Assert.AreEqual(HIT, lost);
            Assert.AreEqual(MAX - HIT, m.Current);
        }

        [Test]
        public void TwoHitsHalfASecondApart_TakeForty_NoIFrames()
        {
            PlayerHealthModel m = Make();

            m.Damage(HIT, T);
            m.Damage(HIT, T + 0.5);

            Assert.AreEqual(MAX - 2 * HIT, m.Current);
        }

        [Test]
        public void HealthAtZero_IsDead_AndRaisesDiedOnce()
        {
            PlayerHealthModel m = Make();
            int died = 0;
            m.Died += () => died++;

            for (int i = 0; i < 6; i++) m.Damage(HIT, T + i);

            Assert.IsTrue(m.IsDead);
            Assert.AreEqual(0, m.Current);
            Assert.AreEqual(1, died);
        }

        [Test]
        public void Drink_UsesAChargeAtThePress()
        {
            PlayerHealthModel m = Make();
            m.Damage(80, T);

            DrinkOutcome o = m.TryDrink(T + 1.0);

            Assert.AreEqual(DrinkOutcome.Drank, o);
            Assert.AreEqual(1, m.TeaCharges);
            Assert.AreEqual(MAX - 80, m.Current, "nothing healed at the press itself");
        }

        [Test]
        public void Drink_HealsSixtyEvenlyOverOneSecond()
        {
            PlayerHealthModel m = Make();
            m.Damage(80, T);
            m.TryDrink(T);

            m.Tick(T + 0.5);
            Assert.AreEqual(20 + 30, m.Current, "half way");
            m.Tick(T + 1.0);
            Assert.AreEqual(20 + 60, m.Current, "done");
            Assert.IsFalse(m.IsHealing);
            m.Tick(T + 3.0);
            Assert.AreEqual(80, m.Current, "no more after the heal time");
        }

        [Test]
        public void Drink_NeverGoesAboveMax()
        {
            PlayerHealthModel m = Make();
            m.Damage(HIT, T);
            m.TryDrink(T);

            m.Tick(T + 1.0);

            Assert.AreEqual(MAX, m.Current);
        }

        [Test]
        public void HitDuringTheHeal_DropsTheRest_ChargeNotReturned()
        {
            PlayerHealthModel m = Make();
            m.Damage(80, T);   // 20
            m.TryDrink(T);
            m.Tick(T + 0.5);   // 50

            m.Damage(HIT, T + 0.5); // 30, the other 30 of the drink is lost
            m.Tick(T + 2.0);

            Assert.AreEqual(30, m.Current);
            Assert.AreEqual(1, m.TeaCharges);
            Assert.IsFalse(m.IsHealing);
        }

        [Test]
        public void FullHealth_IsDenied_NoChargeUsed()
        {
            PlayerHealthModel m = Make();

            Assert.AreEqual(DrinkOutcome.DeniedFullHealth, m.TryDrink(T));
            Assert.AreEqual(2, m.TeaCharges);
        }

        [Test]
        public void NoCharges_IsDenied()
        {
            PlayerHealthModel m = Make();
            m.Damage(HIT, T);
            m.SetTeaCharges(0);

            Assert.AreEqual(DrinkOutcome.DeniedNoCharges, m.TryDrink(T));
            Assert.AreEqual(0, m.TeaCharges);
        }

        [Test]
        public void InsideThePreviousHeal_IsDenied_NoChargeUsed()
        {
            PlayerHealthModel m = Make();
            m.Damage(90, T);
            m.TryDrink(T);

            Assert.AreEqual(DrinkOutcome.DeniedStillHealing, m.TryDrink(T + 0.99));
            Assert.AreEqual(1, m.TeaCharges);
            Assert.AreEqual(DrinkOutcome.DrankLast, m.TryDrink(T + 1.0), "allowed once the heal time is over");
        }

        [Test]
        public void Busy_IsDenied_NoChargeUsed()
        {
            PlayerHealthModel m = Make();
            m.Damage(HIT, T);

            Assert.AreEqual(DrinkOutcome.DeniedBusy, m.TryDrink(T, canDrink: false));
            Assert.AreEqual(2, m.TeaCharges);
        }

        [Test]
        public void LastCharge_IsDrankLast()
        {
            PlayerHealthModel m = Make();
            m.Damage(90, T);

            Assert.AreEqual(DrinkOutcome.Drank, m.TryDrink(T));
            Assert.AreEqual(DrinkOutcome.DrankLast, m.TryDrink(T + 1.5));
            Assert.AreEqual(0, m.TeaCharges);
        }

        [Test]
        public void Heal_AddsUpToMax()
        {
            PlayerHealthModel m = Make();
            m.Damage(30, T);

            m.Heal(20);
            Assert.AreEqual(90, m.Current);
            m.Heal(20);
            Assert.AreEqual(MAX, m.Current);
        }

        [Test]
        public void RefillAll_FillsHealthAndTea()
        {
            PlayerHealthModel m = Make();
            m.Damage(60, T);
            m.SetTeaCharges(0);

            m.RefillAll();

            Assert.AreEqual(MAX, m.Current);
            Assert.AreEqual(2, m.TeaCharges);
        }

        [Test]
        public void SetMaxTeaCharges_RaisesTheCap_ShrineFillsIt()
        {
            PlayerHealthModel m = Make();

            m.SetMaxTeaCharges(3);
            Assert.AreEqual(2, m.TeaCharges, "raising the cap does not fill the new charge");
            m.RefillAll();
            Assert.AreEqual(3, m.TeaCharges);
        }

        [Test]
        public void ConsumeCharge_UsesOneWithoutHealing()
        {
            PlayerHealthModel m = Make();
            m.Damage(50, T);

            Assert.IsTrue(m.ConsumeCharge());
            Assert.AreEqual(1, m.TeaCharges);
            Assert.AreEqual(50, m.Current);
        }

        [Test]
        public void Events_ReportHealthAndTea()
        {
            PlayerHealthModel m = Make();
            var health = new List<int>();
            var tea = new List<int>();
            m.HealthChanged += (c, max) => health.Add(c);
            m.TeaChanged += (c, max) => tea.Add(c);

            m.Damage(HIT, T);
            m.TryDrink(T);
            m.Tick(T + 1.0);

            CollectionAssert.AreEqual(new[] { 80, 100 }, health);
            CollectionAssert.AreEqual(new[] { 1 }, tea);
        }

        [Test]
        public void DeadPlayer_CannotDrink()
        {
            PlayerHealthModel m = Make();
            m.Damage(MAX, T);

            Assert.AreEqual(DrinkOutcome.DeniedBusy, m.TryDrink(T + 1.0));
            Assert.AreEqual(2, m.TeaCharges);
        }
    

        // ---------- LD-01: scripted health (the Prologue's falling beam) ----------

        [Test]
        public void SetHealth_From100_Gives30()
        {
            PlayerHealthModel m = Make();

            Assert.IsTrue(m.SetHealth(30));
            Assert.AreEqual(30, m.Current);
        }

        [Test]
        public void SetHealth_From20_RaisesTo30()
        {
            PlayerHealthModel m = Make();
            m.Damage(80, T);

            m.SetHealth(30);

            Assert.AreEqual(30, m.Current);
        }

        [Test]
        public void SetHealth_ZeroOrNegative_KeepsOne_NeverKills()
        {
            PlayerHealthModel m = Make();
            int died = 0;
            m.Died += () => died++;

            m.SetHealth(0);
            Assert.AreEqual(1, m.Current);
            m.SetHealth(-50);
            Assert.AreEqual(1, m.Current);
            Assert.AreEqual(0, died);
            Assert.IsFalse(m.IsDead);
        }

        [Test]
        public void SetHealth_StopsARunningHeal()
        {
            PlayerHealthModel m = Make();
            m.Damage(60, T);
            m.TryDrink(T);

            m.SetHealth(30);
            m.Tick(T + 2.0);

            Assert.IsFalse(m.IsHealing);
            Assert.AreEqual(30, m.Current, "the drink does not keep healing after the beam");
        }

        [Test]
        public void SetHealth_WhenDead_DoesNothing()
        {
            PlayerHealthModel m = Make();
            m.Damage(MAX, T);

            Assert.IsFalse(m.SetHealth(30));
            Assert.AreEqual(0, m.Current);
        }
}
}
