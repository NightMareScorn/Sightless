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

        [Test]
        public void OldKinds_KeepTheirMeaning_AndNeverRefillTea()
        {
            RespawnPlan inPlace = RespawnRules.Decide(1, false, DEATH, SAFE, DOOR, false);
            RespawnPlan door = RespawnRules.Decide(0, false, DEATH, SAFE, DOOR, false);
            RespawnPlan shrine = RespawnRules.Decide(2, false, DEATH, SAFE, DOOR, true);

            Assert.IsFalse(inPlace.ResetsRoom);
            Assert.IsTrue(door.ResetsRoom);
            Assert.IsTrue(shrine.ResetsRoom);
            Assert.IsFalse(inPlace.RefillsTea || door.RefillsTea || shrine.RefillsTea);
        }
    }
}
