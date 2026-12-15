using NUnit.Framework;
using Sightless.Player;
using UnityEngine;

namespace Sightless.Tests.Player
{
    /// <summary>
    /// LD-01 spec F: the Prologue's checkpoint respawn (moved to the beat's point, no Tea used, Tea refilled, room not
    /// reset), and the three DEV-08 kinds unchanged by it.
    /// </summary>
    public class RespawnRulesTests
    {
        private static readonly Vector2 POINT = new Vector2(61f, 1f);
        private static readonly Vector2 DEATH = new Vector2(3f, 0f);
        private static readonly Vector2 SAFE = new Vector2(15f, 0f);
        private static readonly Vector2 DOOR = new Vector2(-10f, 0f);

        [Test]
        public void Checkpoint_MovesToThePoint_UsesNoTea_RefillsTea_DoesNotResetTheRoom()
        {
            RespawnPlan p = RespawnRules.Checkpoint(POINT);

            Assert.AreEqual(RespawnKind.Checkpoint, p.Kind);
            Assert.AreEqual(POINT, p.Position);
            Assert.IsTrue(p.Moves);
            Assert.IsFalse(p.ConsumesTea);
            Assert.IsTrue(p.RefillsTea);
            Assert.IsFalse(p.ResetsRoom);
        }

        private static readonly Vector2 ASH = new Vector2(-40f, 0f);

        [Test]
        public void OldKinds_KeepTheirMeaning_AndNeverRefillTea()
        {
            RespawnPlan inPlace = RespawnRules.Decide(1, false, DEATH, SAFE, DOOR);
            RespawnPlan door = RespawnRules.Decide(0, false, DEATH, SAFE, DOOR);

            Assert.IsFalse(inPlace.ResetsRoom);
            Assert.IsTrue(door.ResetsRoom);
            Assert.IsFalse(inPlace.RefillsTea || door.RefillsTea);
        }

        [Test]
        public void TeaLeft_WithADreamLoop_IsStillInPlace_AndUsesACharge()
        {
            RespawnPlan hit = RespawnRules.Decide(2, false, DEATH, SAFE, DOOR, ASH);
            RespawnPlan hazard = RespawnRules.Decide(1, true, DEATH, SAFE, DOOR, ASH);

            Assert.AreEqual(RespawnKind.InPlace, hit.Kind);
            Assert.AreEqual(DEATH, hit.Position);
            Assert.IsFalse(hit.Moves);
            Assert.AreEqual(RespawnKind.InPlace, hazard.Kind);
            Assert.AreEqual(SAFE, hazard.Position);
            Assert.IsTrue(hit.ConsumesTea && hazard.ConsumesTea);
        }

        [Test]
        public void NoTea_WithADreamLoop_WakesAtTheAshShrine_ResetsTheArea_RefillsTea()
        {
            RespawnPlan p = RespawnRules.Decide(0, true, DEATH, SAFE, DOOR, ASH);

            Assert.AreEqual(RespawnKind.DreamWake, p.Kind);
            Assert.AreEqual(ASH, p.Position);
            Assert.IsTrue(p.Moves);
            Assert.IsTrue(p.ResetsArea);
            Assert.IsFalse(p.ResetsRoom);
            Assert.IsTrue(p.RefillsTea);
            Assert.IsFalse(p.ConsumesTea);
        }

        [Test]
        public void NoTea_WithoutADreamLoop_GoesToTheRoomsDoor()
        {
            RespawnPlan p = RespawnRules.Decide(0, false, DEATH, SAFE, DOOR, null);

            Assert.AreEqual(RespawnKind.RoomEntry, p.Kind);
            Assert.AreEqual(DOOR, p.Position);
            Assert.IsFalse(p.ResetsArea);
        }
    }
}
