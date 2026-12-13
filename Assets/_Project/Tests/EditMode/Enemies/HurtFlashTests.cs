using NUnit.Framework;
using Sightless.Combat;
using Sightless.Enemies;
using UnityEngine;

namespace Sightless.Tests.Enemies
{
    /// <summary>
    /// DEV-26 E: an ordinary enemy flushes red for 0.1 s after each damaging hit instead of playing Hurt; never for a guarded
    /// Strike (0 damage) or the killing hit. Ordinary enemies never start the Hurt clip.
    /// </summary>
    public class HurtFlashTests
    {
        private const double T0 = 50.0;
        private const double SECONDS = 0.1;
        private const float EPS = 1e-5f;
        private static readonly Color Tint = new Color(1f, 0.45f, 0.45f, 1f);

        private static StrikeOutcome Hit(int damage, bool killed = false) =>
            new StrikeOutcome(damage, false, VulnerabilityState.Normal, killed);

        [Test]
        public void DamagingHit_FlushesForPointOneSecond()
        {
            var f = new HurtFlash(SECONDS);
            Assert.IsTrue(f.OnDamaged(Hit(10), T0));
            Assert.IsTrue(f.IsOnAt(T0));
            Assert.IsTrue(f.IsOnAt(T0 + SECONDS - 0.001));
            Assert.IsFalse(f.IsOnAt(T0 + SECONDS));
            Assert.IsFalse(f.IsOnAt(T0 - 0.001));
        }

        [Test]
        public void HitWhileFlushing_StartsItAgain()
        {
            var f = new HurtFlash(SECONDS);
            f.OnDamaged(Hit(10), T0);
            f.OnDamaged(Hit(10), T0 + 0.08);
            Assert.IsTrue(f.IsOnAt(T0 + 0.15));
            Assert.IsFalse(f.IsOnAt(T0 + 0.08 + SECONDS));
        }

        [Test]
        public void GuardedStrike_DoesNotFlush()
        {
            var f = new HurtFlash(SECONDS);
            Assert.IsFalse(f.OnDamaged(StrikeOutcome.GuardedStrike(VulnerabilityState.Normal), T0));
            Assert.IsFalse(f.IsOnAt(T0));
        }

        [Test]
        public void KillingHit_DoesNotFlush()
        {
            var f = new HurtFlash(SECONDS);
            Assert.IsFalse(f.OnDamaged(Hit(10, killed: true), T0));
            Assert.IsFalse(f.IsOnAt(T0));
        }

        [Test]
        public void ReflectedDarts_Flush()
        {
            var f = new HurtFlash(SECONDS);
            Assert.IsTrue(f.OnDamaged(StrikeOutcome.Direct(15, VulnerabilityState.Normal, false), T0));
        }

        [Test]
        public void Reset_EndsTheFlush()
        {
            var f = new HurtFlash(SECONDS);
            f.OnDamaged(Hit(10), T0);
            f.Reset();
            Assert.IsFalse(f.IsOnAt(T0 + 0.01));
        }

        [Test]
        public void Compose_Sprite_MultipliesTheTint_KeepsAlpha()
        {
            Color c = HurtFlash.Compose(new Color(1f, 1f, 1f, 0.5f), Tint, on: true, replace: false);
            Assert.AreEqual(1f, c.r, EPS);
            Assert.AreEqual(0.45f, c.g, EPS);
            Assert.AreEqual(0.45f, c.b, EPS);
            Assert.AreEqual(0.5f, c.a, EPS);
        }

        [Test]
        public void Compose_Placeholder_ShowsTheTintItself()
        {
            var swingRed = new Color(0.8f, 0.24f, 0.24f, 1f);
            Assert.AreEqual(Tint, HurtFlash.Compose(swingRed, Tint, on: true, replace: true));
        }

        [Test]
        public void Compose_Off_KeepsTheBaseColour()
        {
            Assert.AreEqual(Color.white, HurtFlash.Compose(Color.white, Tint, on: false, replace: false));
        }

        [Test]
        public void DefaultConfig_IsTheSpecTintAndLength()
        {
            var cfg = ScriptableObject.CreateInstance<EnemyFeedbackConfig>();
            Assert.AreEqual(Tint, cfg.HurtFlashTint);
            Assert.AreEqual((float)SECONDS, cfg.HurtFlashSeconds, EPS);
            Object.DestroyImmediate(cfg);
        }

        // ---------- no Hurt clip for ordinary enemies ----------

        [Test]
        public void HurtStart_OrdinaryEnemy_NeverStartsHurt()
        {
            Assert.AreEqual(double.NegativeInfinity,
                EnemyAnimationModel.HurtStart(false, Hit(10), T0, double.NegativeInfinity));
        }

        [Test]
        public void HurtStart_EnemyThatPlaysHurt_StartsOnADamagingHitOnly()
        {
            Assert.AreEqual(T0, EnemyAnimationModel.HurtStart(true, Hit(10), T0, double.NegativeInfinity));
            Assert.AreEqual(1.0, EnemyAnimationModel.HurtStart(true, Hit(0), T0, 1.0));
            Assert.AreEqual(1.0, EnemyAnimationModel.HurtStart(true, Hit(10, killed: true), T0, 1.0));
        }
    }
}
