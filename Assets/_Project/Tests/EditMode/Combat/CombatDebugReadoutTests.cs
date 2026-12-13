using NUnit.Framework;
using Sightless.Combat;

namespace Sightless.Tests.Combat
{
    /// <summary>DEV-07 spec I: the sandbox readout shows each enemy's health and damage window.</summary>
    public class CombatDebugReadoutTests
    {
        [Test]
        public void EnemyLine_Guarding_ShowsHealthOnly()
        {
            string line = CombatDebugReadout.EnemyLine("Saber Bandit", true, 40, 40, VulnerabilityState.Normal, 0, false, false);
            Assert.AreEqual("Saber Bandit  HP 40/40  guarding", line);
        }

        [Test]
        public void EnemyLine_Opening_ShowsTimeLeft_AndIsNotRevealed()
        {
            string line = CombatDebugReadout.EnemyLine("Saber Bandit", true, 30, 40, VulnerabilityState.Opening, 0.42, false, false);
            Assert.AreEqual("Saber Bandit  HP 30/40  OPEN 0.42 s", line);
        }

        [Test]
        public void EnemyLine_Stagger_ShowsCounterAndRevealed()
        {
            string ready = CombatDebugReadout.EnemyLine("Spearman", true, 50, 50, VulnerabilityState.Staggered, 0.8, false, true);
            string used = CombatDebugReadout.EnemyLine("Spearman", true, 15, 50, VulnerabilityState.Staggered, 0.3, true, true);

            Assert.AreEqual("Spearman  HP 50/50  STAGGER 0.80 s (Counter ready)  REVEALED", ready);
            Assert.AreEqual("Spearman  HP 15/50  STAGGER 0.30 s (Counter used)  REVEALED", used);
        }

        [Test]
        public void TurnsLine_GroupsTheTurnsOfOneEnemy_AndShowsHowManyWereGiven()
        {
            string line = CombatDebugReadout.TurnsLine(new[] { "Spear", "Spear", "Saber", "Darts", "Darts" }, 3);

            Assert.AreEqual("Turns: [Spear Spear | Saber | Darts Darts] → 3/5", line);
        }

        [Test]
        public void TurnsLine_NoBlock_IsOwnRhythm()
        {
            Assert.AreEqual("Turns: own rhythm", CombatDebugReadout.TurnsLine(null, 0));
        }

        [Test]
        public void EnemyLine_OffOrDead()
        {
            Assert.AreEqual("Dart Thrower  (off)",
                CombatDebugReadout.EnemyLine("Dart Thrower", false, 25, 25, VulnerabilityState.Normal, 0, false, false));
            Assert.AreEqual("Dart Thrower  HP 0/25  dead",
                CombatDebugReadout.EnemyLine("Dart Thrower", true, 0, 25, VulnerabilityState.Normal, 0, false, false));
        }

        [Test]
        public void StruckLine_ReflectedDarts_IsDamageNotAGuardedStrike()
        {
            string line = CombatDebugReadout.StruckLine("Dart Thrower",
                StrikeOutcome.Direct(10, VulnerabilityState.Normal, killed: true));
            Assert.AreEqual("[Damage] Dart Thrower: 10 dmg (not a Strike), killed", line);
        }

        [Test]
        public void StruckLine_GuardedStrike_IsStrike()
        {
            string line = CombatDebugReadout.StruckLine("Saber Bandit", StrikeOutcome.GuardedStrike(VulnerabilityState.Normal));
            Assert.AreEqual("[Strike] Saber Bandit: guarded (0)", line);
        }

        [Test]
        public void StruckLine_StrikeOutsideTheWindows_ShowsTheDamage()
        {
            string line = CombatDebugReadout.StruckLine("Saber Bandit", new StrikeOutcome(10, false, VulnerabilityState.Normal));
            Assert.AreEqual("[Strike] Saber Bandit: 10 dmg in Normal", line);
        }
    }
}
