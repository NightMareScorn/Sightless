using NUnit.Framework;
using Sightless.Player;
using UnityEngine;

namespace Sightless.Tests.Player
{
    /// <summary>
    /// DEV-02: collision, corner correction (≤ 0.25 u) and ledge pop (≤ 0.2 u) from GDD 2.8,
    /// using the Disciple's 0.6 × 1.6 u collider (GDD 2.1) against fake static boxes.
    /// Positions are collider centres.
    /// </summary>
    public class KinematicMover2DTests
    {
        private static readonly Vector2 SIZE = new Vector2(0.6f, 1.6f);
        private const float HALF_W = 0.3f;
        private const float HALF_H = 0.8f;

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

        /// <summary>Centre y of a collider resting on a surface at <paramref name="top"/>.</summary>
        private float RestingOn(float top) => top + HALF_H + _skin;

        // ---------- ground and walls ----------

        [Test]
        public void Move_StandingStillOnFloor_ReportsGrounded()
        {
            var world = new FakeBoxWorld().Add(-10, -1, 10, 0);
            var start = new Vector2(0f, RestingOn(0f));

            MoveResult r = Mover(world).Move(start, Vector2.zero, airborne: false);

            Assert.IsTrue(r.Grounded);
            Assert.AreEqual(start.y, r.Position.y, 1e-5f);
        }

        [Test]
        public void Move_FallingOntoFloor_StopsAboveFloorAndGrounded()
        {
            var world = new FakeBoxWorld().Add(-10, -1, 10, 0);

            MoveResult r = Mover(world).Move(new Vector2(0f, 2f), new Vector2(0f, -3f), airborne: true);

            Assert.IsTrue(r.Grounded);
            Assert.That(r.Position.y - HALF_H, Is.InRange(0f, 2f * _skin), "feet rest within skin of the floor");
        }

        [Test]
        public void Move_WalkedPastLedge_NotGrounded()
        {
            var world = new FakeBoxWorld().Add(-10, -1, 0, 0);

            MoveResult r = Mover(world).Move(new Vector2(0.5f, RestingOn(0f)), Vector2.zero, airborne: false);

            Assert.IsFalse(r.Grounded);
        }

        [Test]
        public void Move_RunningIntoWall_StopsAtWallAndFlagsIt()
        {
            var world = new FakeBoxWorld().Add(-10, -1, 10, 0).Add(1, 0, 2, 5);

            MoveResult r = Mover(world).Move(new Vector2(0f, RestingOn(0f)), new Vector2(2f, 0f), airborne: false);

            Assert.IsTrue(r.HitWallRight);
            Assert.That(1f - (r.Position.x + HALF_W), Is.InRange(0f, 2f * _skin), "right edge stops at the wall");
        }

        // ---------- corner correction (GDD 2.8: ≤ 0.25 u) ----------

        [Test]
        public void CornerCorrection_HeadClipsCeilingEdgeBy01_NudgedAsideAndKeepsRising()
        {
            // Ceiling starts at x = 0.2; the collider's right edge (0.3) overlaps it by 0.1 u.
            var world = new FakeBoxWorld().Add(0.2f, 3f, 5f, 4f);
            var start = new Vector2(0f, 3f - HALF_H - 0.05f);

            MoveResult r = Mover(world).Move(start, new Vector2(0f, 0.5f), airborne: true);

            Assert.IsTrue(r.CornerCorrected);
            Assert.IsFalse(r.HitCeiling);
            Assert.That(r.Position.x, Is.InRange(-_config.CornerCorrectionDistance, -0.08f), "nudged left, away from the ceiling");
            Assert.AreEqual(start.y + 0.5f, r.Position.y, 1e-5f, "full rise kept");
        }

        [Test]
        public void CornerCorrection_OverlapBeyond025_HitsCeiling()
        {
            // Ceiling starts at x = 0.0; overlap is 0.3 u, more than the 0.25 u allowed.
            var world = new FakeBoxWorld().Add(0f, 3f, 5f, 4f);
            var start = new Vector2(0f, 3f - HALF_H - 0.05f);

            MoveResult r = Mover(world).Move(start, new Vector2(0f, 0.5f), airborne: true);

            Assert.IsFalse(r.CornerCorrected);
            Assert.IsTrue(r.HitCeiling);
            Assert.AreEqual(0f, r.Position.x, 1e-5f);
        }

        // ---------- ledge pop (GDD 2.8: ≤ 0.2 u) ----------

        [Test]
        public void LedgePop_FeetBelowLedgeTopBy01InAir_PopsOntoLedge()
        {
            var world = new FakeBoxWorld().Add(1f, -1f, 3f, 1f);
            var start = new Vector2(1f - HALF_W - _skin - 0.01f, 1f - 0.1f + HALF_H);

            MoveResult r = Mover(world).Move(start, new Vector2(0.2f, 0f), airborne: true);

            Assert.IsTrue(r.LedgePopped);
            Assert.IsFalse(r.HitWallRight);
            Assert.AreEqual(start.x + 0.2f, r.Position.x, 1e-5f, "full sideways move kept");
            Assert.That(r.Position.y - start.y, Is.InRange(0.085f, _config.LedgePopHeight + 1e-4f), "popped up by at most 0.2 u");
        }

        [Test]
        public void LedgePop_FeetBelowLedgeTopBy03_BlockedByWall()
        {
            var world = new FakeBoxWorld().Add(1f, -1f, 3f, 1f);
            var start = new Vector2(1f - HALF_W - _skin - 0.01f, 1f - 0.3f + HALF_H);

            MoveResult r = Mover(world).Move(start, new Vector2(0.2f, 0f), airborne: true);

            Assert.IsFalse(r.LedgePopped);
            Assert.IsTrue(r.HitWallRight);
        }

        [Test]
        public void LedgePop_OnGround_DoesNotPop()
        {
            var world = new FakeBoxWorld().Add(-10, -1, 10, 0).Add(1f, 0f, 3f, 0.1f);
            var start = new Vector2(1f - HALF_W - _skin - 0.01f, RestingOn(0f));

            MoveResult r = Mover(world).Move(start, new Vector2(0.2f, 0f), airborne: false);

            Assert.IsFalse(r.LedgePopped);
            Assert.IsTrue(r.HitWallRight);
        }
    }
}
