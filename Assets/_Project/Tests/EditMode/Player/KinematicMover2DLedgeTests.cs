using NUnit.Framework;
using Sightless.Player;
using UnityEngine;

namespace Sightless.Tests.Player
{
    /// <summary>
    /// DEV-03: ledge detection (hands within 0.3 u of a ledge top, GDD 2.1) and one-way
    /// platforms (land from above, pass from below and from the side, drop through), using
    /// the Disciple's 0.6 × 1.6 u collider against fake static boxes. Positions are collider centres.
    /// </summary>
    public class KinematicMover2DLedgeTests
    {
        private static readonly Vector2 SIZE = new Vector2(0.6f, 1.6f);
        private const float HALF_W = 0.3f;
        private const float HALF_H = 0.8f;
        private const float WALL_X = 1f;
        private const float HANDS_Y = 5f;

        private PlayerMovementConfig _config;
        private float _skin;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<PlayerMovementConfig>();
            _skin = _config.SkinWidth;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_config);

        private KinematicMover2D Mover(FakeBoxWorld world) => new KinematicMover2D(world, SIZE, _config);

        /// <summary>Collider pressed against a wall at x = 1 with its top (hands) at y = 5.</summary>
        private static Vector2 AgainstWall => new Vector2(WALL_X - HALF_W - 0.005f, HANDS_Y - HALF_H);

        private static FakeBoxWorld WallWithTop(float top) => new FakeBoxWorld().Add(WALL_X, -10f, WALL_X + 3f, top);

        // ---------- ledge grab ----------

        [TestCase(0.2f, TestName = "TryFindLedge_LedgeTop02AboveHands_Found")]
        [TestCase(0f, TestName = "TryFindLedge_LedgeTopAtHands_Found")]
        [TestCase(-0.25f, TestName = "TryFindLedge_LedgeTop025BelowHands_Found")]
        public void TryFindLedge_WithinReach_StandsOnLedgeTop(float topAboveHands)
        {
            float top = HANDS_Y + topAboveHands;

            bool found = Mover(WallWithTop(top)).TryFindLedge(AgainstWall, 1, out Vector2 stand);

            Assert.IsTrue(found);
            Assert.AreEqual(top + HALF_H, stand.y, 1e-4f, "feet on the ledge top");
            Assert.GreaterOrEqual(stand.x - HALF_W, WALL_X, "whole collider over the ledge");
        }

        [TestCase(0.4f, TestName = "TryFindLedge_LedgeTop04AboveHands_NotFound")]
        [TestCase(-0.4f, TestName = "TryFindLedge_LedgeTop04BelowHands_NotFound")]
        public void TryFindLedge_OutOfReach_NotFound(float topAboveHands)
        {
            bool found = Mover(WallWithTop(HANDS_Y + topAboveHands)).TryFindLedge(AgainstWall, 1, out _);

            Assert.IsFalse(found);
        }

        [Test]
        public void TryFindLedge_NoWallInFront_NotFound()
        {
            var world = WallWithTop(HANDS_Y);
            Vector2 away = AgainstWall - new Vector2(0.5f, 0f);

            Assert.IsFalse(Mover(world).TryFindLedge(away, 1, out _));
        }

        [Test]
        public void TryFindLedge_WrongSide_NotFound()
        {
            Assert.IsFalse(Mover(WallWithTop(HANDS_Y)).TryFindLedge(AgainstWall, -1, out _));
        }

        [Test]
        public void TryFindLedge_NoRoomToStandOnLedge_NotFound()
        {
            // Ceiling 1 u above the ledge top: the 1.6 u Disciple cannot stand there.
            var world = WallWithTop(HANDS_Y).Add(WALL_X, HANDS_Y + 1f, WALL_X + 3f, HANDS_Y + 2f);

            Assert.IsFalse(Mover(world).TryFindLedge(AgainstWall, 1, out _));
        }

        [Test]
        public void TryFindLedge_WallOnLeft_FoundOnLeft()
        {
            var world = new FakeBoxWorld().Add(-4f, -10f, -1f, HANDS_Y);
            var start = new Vector2(-1f + HALF_W + 0.005f, HANDS_Y - HALF_H);

            bool found = Mover(world).TryFindLedge(start, -1, out Vector2 stand);

            Assert.IsTrue(found);
            Assert.LessOrEqual(stand.x + HALF_W, -1f);
            Assert.AreEqual(HANDS_Y + HALF_H, stand.y, 1e-4f);
        }

        [Test]
        public void TryFindLedge_OneWayPlatformAtHands_NotGrabbed()
        {
            var world = new FakeBoxWorld().AddOneWay(WALL_X, HANDS_Y - 0.5f, WALL_X + 3f, HANDS_Y);

            Assert.IsFalse(Mover(world).TryFindLedge(AgainstWall, 1, out _));
        }

        // ---------- one-way platforms ----------

        [Test]
        public void OneWay_FallingOntoIt_LandsAndReportsOneWay()
        {
            var world = new FakeBoxWorld().AddOneWay(-5f, 1.5f, 5f, 2f);

            MoveResult r = Mover(world).Move(new Vector2(0f, 3f), new Vector2(0f, -1f), airborne: true);

            Assert.IsTrue(r.Grounded);
            Assert.IsTrue(r.GroundIsOneWay);
            Assert.That(r.Position.y - HALF_H, Is.InRange(2f, 2f + 2f * _skin));
        }

        [Test]
        public void OneWay_DroppingThrough_FallsPast()
        {
            var world = new FakeBoxWorld().AddOneWay(-5f, 1.5f, 5f, 2f);
            var start = new Vector2(0f, 2f + HALF_H);

            MoveResult r = Mover(world).Move(start, new Vector2(0f, -0.5f), airborne: true, includeOneWay: false);

            Assert.IsFalse(r.Grounded);
            Assert.AreEqual(start.y - 0.5f, r.Position.y, 1e-5f);
        }

        [Test]
        public void OneWay_StartingInsideIt_FallsOn()
        {
            var world = new FakeBoxWorld().AddOneWay(-5f, 1.5f, 5f, 2f);
            var start = new Vector2(0f, 1.8f + HALF_H); // feet 0.2 u inside the platform

            MoveResult r = Mover(world).Move(start, new Vector2(0f, -0.3f), airborne: true);

            Assert.IsFalse(r.Grounded);
        }

        [Test]
        public void OneWay_JumpingUpThroughIt_NoCeiling()
        {
            var world = new FakeBoxWorld().AddOneWay(-5f, 3f, 5f, 3.5f);
            var start = new Vector2(0f, 3f - HALF_H - 0.05f);

            MoveResult r = Mover(world).Move(start, new Vector2(0f, 0.5f), airborne: true);

            Assert.IsFalse(r.HitCeiling);
            Assert.AreEqual(start.y + 0.5f, r.Position.y, 1e-5f);
        }

        [Test]
        public void OneWay_RunningIntoItsSide_NoWall()
        {
            var world = new FakeBoxWorld().Add(-10f, -1f, 10f, 0f).AddOneWay(1f, 0.5f, 3f, 1f);
            var start = new Vector2(0.6f, HALF_H + _skin);

            MoveResult r = Mover(world).Move(start, new Vector2(0.5f, 0f), airborne: false);

            Assert.IsFalse(r.HitWallRight);
            Assert.AreEqual(start.x + 0.5f, r.Position.x, 1e-5f);
        }

        [Test]
        public void OneWay_SolidAtSameHeight_GroundIsNotOneWay()
        {
            var world = new FakeBoxWorld().AddOneWay(-5f, -0.5f, 0f, 0f).Add(0f, -1f, 5f, 0f);
            var start = new Vector2(0f, HALF_H + _skin);

            MoveResult r = Mover(world).Move(start, Vector2.zero, airborne: false);

            Assert.IsTrue(r.Grounded);
            Assert.IsFalse(r.GroundIsOneWay, "standing half on solid ground: no drop-through");
        }
    }
}
