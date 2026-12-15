using NUnit.Framework;
using Sightless.Player;
using UnityEngine;

namespace Sightless.Tests.Player
{
    /// <summary>DEV-08 spec B, D, E (GDD 2.6, 2.7): the Tea lock, death and respawn, hazard return, and the respawn rule.</summary>
    public class PlayerLifeModelTests
    {
        private const double T = 20.0;
        private const double EPS = 1e-6;
        private static readonly Vector2 DEATH = new Vector2(3f, 0f);
        private static readonly Vector2 SAFE = new Vector2(15f, 0f);
        private static readonly Vector2 DOOR = new Vector2(-10f, 0f);

        private static RespawnPlan InPlace => RespawnRules.Decide(1, false, DEATH, SAFE, DOOR);

        [Test]
        public void Drinking_LocksControlsForPointFourSeconds()
        {
            var m = new PlayerLifeModel();

            m.StartDrink(T);

            Assert.IsTrue(m.ControlsLocked(T + 0.39));
            Assert.IsTrue(m.IsDrinking(T + 0.39));
            Assert.IsFalse(m.ControlsLocked(T + 0.4 + EPS));
            Assert.IsFalse(m.IsInvulnerable(T + 0.1), "drinking is not invulnerable");
        }

        [Test]
        public void Death_LocksAndProtectsForOneSecond_ThenRespawns()
        {
            var m = new PlayerLifeModel();

            m.BeginDeath(T, InPlace);

            Assert.IsTrue(m.ControlsLocked(T + 0.99));
            Assert.IsTrue(m.IsInvulnerable(T + 0.99));
            Assert.AreEqual(LifeEvent.None, m.Tick(T + 0.99));
            Assert.AreEqual(LifeEvent.Respawned, m.Tick(T + 1.0));
            Assert.IsFalse(m.ControlsLocked(T + 1.0), "controls back right at the respawn");
            Assert.AreEqual(RespawnKind.InPlace, m.PendingRespawn.Kind);
        }

        [Test]
        public void Respawn_IsInvulnerableForThreeSeconds()
        {
            var m = new PlayerLifeModel();
            m.BeginDeath(T, InPlace);
            m.Tick(T + 1.2); // a late frame: the respawn still counts from T + 1.0

            Assert.IsTrue(m.IsInvulnerable(T + 1.0 + 2.99));
            Assert.IsFalse(m.IsInvulnerable(T + 1.0 + 3.0 + EPS));
            Assert.AreEqual(2.0, m.InvulnerableRemaining(T + 2.0), EPS);
        }

        [Test]
        public void Death_HoldsEnemiesUntilOneAndAHalfSecondsAfterTheRespawn()
        {
            var m = new PlayerLifeModel();

            m.BeginDeath(T, InPlace);

            Assert.AreEqual(T + 1.0 + 1.5, m.EnemiesHeldUntil, EPS);
        }

        [Test]
        public void Death_CancelsTheTeaLock()
        {
            var m = new PlayerLifeModel();
            m.StartDrink(T);

            m.BeginDeath(T + 0.1, InPlace);
            m.Tick(T + 1.1);

            Assert.IsFalse(m.ControlsLocked(T + 1.1));
        }

        [Test]
        public void HazardReturn_LocksForHalfASecond_ThenOneSecondInvulnerable()
        {
            var m = new PlayerLifeModel();

            m.BeginHazardReturn(T, SAFE);

            Assert.IsTrue(m.ControlsLocked(T + 0.49));
            Assert.IsTrue(m.IsInvulnerable(T + 0.49));
            Assert.AreEqual(LifeEvent.ReturnedToSafeGround, m.Tick(T + 0.5));
            Assert.AreEqual(SAFE, m.PendingSafePoint);
            Assert.IsFalse(m.ControlsLocked(T + 0.5));
            Assert.IsTrue(m.IsInvulnerable(T + 1.49));
            Assert.IsFalse(m.IsInvulnerable(T + 1.5 + EPS));
        }

        [Test]
        public void HazardReturn_DuringRespawnInvulnerability_KeepsTheLongerOne()
        {
            var m = new PlayerLifeModel();
            m.BeginDeath(T, RespawnRules.Decide(1, false, Vector2.zero, SAFE, Vector2.zero));
            m.Tick(T + 1.0); // invulnerable until T + 4.0

            m.BeginHazardReturn(T + 1.5, SAFE);
            m.Tick(T + 2.0);

            Assert.AreEqual(2.0, m.InvulnerableRemaining(T + 2.0), EPS);
        }

        [Test]
        public void HazardReturn_NearTheEndOfInvulnerability_GivesAtLeastOneSecond()
        {
            var m = new PlayerLifeModel();
            m.BeginDeath(T, RespawnRules.Decide(1, false, Vector2.zero, SAFE, Vector2.zero));
            m.Tick(T + 1.0); // invulnerable until T + 4.0

            m.BeginHazardReturn(T + 3.8, SAFE);
            m.Tick(T + 4.3);

            Assert.AreEqual(1.0, m.InvulnerableRemaining(T + 4.3), EPS);
        }

        [Test]
        public void HazardReturn_DoesNotHoldEnemies()
        {
            var m = new PlayerLifeModel();

            m.BeginHazardReturn(T, SAFE);

            Assert.AreEqual(double.NegativeInfinity, m.EnemiesHeldUntil);
        }

        [Test]
        public void DeathDuringAHazardReturn_IsTheDeathRule()
        {
            var m = new PlayerLifeModel();
            m.BeginHazardReturn(T, SAFE);

            Assert.IsTrue(m.BeginDeath(T + 0.1, InPlace));
            Assert.AreEqual(LifeState.Dying, m.State);
        }

        [Test]
        public void Rules_TeaLeft_RespawnsInPlace_UsingACharge()
        {
            RespawnPlan p = RespawnRules.Decide(2, false, DEATH, SAFE, DOOR);

            Assert.AreEqual(RespawnKind.InPlace, p.Kind);
            Assert.AreEqual(DEATH, p.Position);
            Assert.IsTrue(p.ConsumesTea);
            Assert.IsFalse(p.ResetsRoom);
            Assert.IsFalse(p.Moves);
        }

        [Test]
        public void Rules_TeaLeft_DeathByHazard_RespawnsAtSafeGround()
        {
            RespawnPlan p = RespawnRules.Decide(1, true, DEATH, SAFE, DOOR);

            Assert.AreEqual(RespawnKind.InPlace, p.Kind);
            Assert.AreEqual(SAFE, p.Position);
            Assert.IsTrue(p.Moves);
        }

        [Test]
        public void Rules_NoTea_GoesToTheDoor_AndResetsTheRoom()
        {
            RespawnPlan p = RespawnRules.Decide(0, true, DEATH, SAFE, DOOR);

            Assert.AreEqual(RespawnKind.RoomEntry, p.Kind);
            Assert.AreEqual(DOOR, p.Position);
            Assert.IsFalse(p.ConsumesTea);
            Assert.IsTrue(p.ResetsRoom);
        }

        private static readonly Vector2 ASH = new Vector2(-40f, 0f);
        private static RespawnPlan Dream => RespawnRules.Decide(0, false, DEATH, SAFE, DOOR, ASH);

        [Test]
        public void DreamWake_DarkensAfterTheDeathTime_ThenResetsOnTheBlackScreen()
        {
            var m = new PlayerLifeModel();

            m.BeginDeath(T, Dream);

            Assert.AreEqual(0f, m.ScreenDarkness(T + 0.99), 1e-5f, "the death time is not dark yet");
            Assert.AreEqual(0.5f, m.ScreenDarkness(T + 1.3), 1e-4f, "half way through the 0.6 s fade out");
            Assert.AreEqual(LifeEvent.None, m.Tick(T + 1.59));
            Assert.AreEqual(LifeEvent.DreamReset, m.Tick(T + 1.6));
            Assert.AreEqual(LifeEvent.None, m.Tick(T + 1.7), "the reset happens once");
            Assert.AreEqual(1f, m.ScreenDarkness(T + 1.85), 1e-5f, "black for 0.3 s");
            Assert.AreEqual(0.5f, m.ScreenDarkness(T + 2.2), 1e-4f, "half way through the 0.6 s fade in");
        }

        [Test]
        public void DreamWake_StaysLockedAndProtectedUntilTheScreenIsLight()
        {
            var m = new PlayerLifeModel();
            m.BeginDeath(T, Dream);
            m.Tick(T + 1.6);

            Assert.IsTrue(m.ControlsLocked(T + 2.49));
            Assert.IsTrue(m.IsInvulnerable(T + 2.49));
            Assert.AreEqual(LifeEvent.None, m.Tick(T + 2.49));
            Assert.AreEqual(LifeEvent.Respawned, m.Tick(T + 2.5));
            Assert.IsFalse(m.ControlsLocked(T + 2.5));
            Assert.AreEqual(0f, m.ScreenDarkness(T + 2.5), 1e-5f);
        }

        [Test]
        public void DreamWake_InvulnerabilityAndEnemyHold_CountFromTheEndOfTheFadeIn()
        {
            var m = new PlayerLifeModel();

            m.BeginDeath(T, Dream);
            m.Tick(T + 1.6);
            m.Tick(T + 2.5);

            Assert.AreEqual(T + 2.5 + 1.5, m.EnemiesHeldUntil, EPS);
            Assert.IsTrue(m.IsInvulnerable(T + 2.5 + 2.99));
            Assert.IsFalse(m.IsInvulnerable(T + 2.5 + 3.0 + EPS));
        }

        [Test]
        public void DreamWake_ALongFrame_StillResetsBeforeTheRespawn()
        {
            var m = new PlayerLifeModel();
            m.BeginDeath(T, Dream);

            Assert.AreEqual(LifeEvent.DreamReset, m.Tick(T + 5.0));
            Assert.AreEqual(LifeEvent.Respawned, m.Tick(T + 5.0));
        }

        [Test]
        public void OrdinaryDeath_HasNoDarkness_AndNoDreamReset()
        {
            var m = new PlayerLifeModel();

            m.BeginDeath(T, InPlace);

            Assert.AreEqual(0f, m.ScreenDarkness(T + 0.9), 1e-5f);
            Assert.AreEqual(LifeEvent.Respawned, m.Tick(T + 1.0));
        }
    }
}
