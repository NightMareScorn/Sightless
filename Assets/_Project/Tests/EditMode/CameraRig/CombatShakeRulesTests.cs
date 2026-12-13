using NUnit.Framework;
using Sightless.CameraRig;
using Sightless.Combat;

namespace Sightless.Tests.CameraRig
{
    /// <summary>LD-01 Q14 (GDD 2.10, GD-07): an enemy hit that took health shakes Hit, a Counter shakes Counter, nothing else.</summary>
    public class CombatShakeRulesTests
    {
        [Test]
        public void HealthLost_ShakesHit()
        {
            Assert.AreEqual(ShakeKind.Hit, CombatShakeRules.ForPlayerDamage(20));
        }

        [Test]
        public void NothingLost_DoesNotShake()
        {
            Assert.IsNull(CombatShakeRules.ForPlayerDamage(0));
        }

        [Test]
        public void Counter_ShakesCounter()
        {
            var counter = new StrikeOutcome(30, true, VulnerabilityState.Staggered);

            Assert.AreEqual(ShakeKind.Counter, CombatShakeRules.ForStrike(counter));
        }

        [Test]
        public void OrdinaryStrike_Guarded_OrDirectDamage_DoNotShake()
        {
            Assert.IsNull(CombatShakeRules.ForStrike(new StrikeOutcome(10, false, VulnerabilityState.Opening)));
            Assert.IsNull(CombatShakeRules.ForStrike(StrikeOutcome.GuardedStrike(VulnerabilityState.Normal)));
            Assert.IsNull(CombatShakeRules.ForStrike(new StrikeOutcome(10, false, VulnerabilityState.Normal)));
            Assert.IsNull(CombatShakeRules.ForStrike(StrikeOutcome.Direct(15, VulnerabilityState.Normal, false)));
        }
    }
}
