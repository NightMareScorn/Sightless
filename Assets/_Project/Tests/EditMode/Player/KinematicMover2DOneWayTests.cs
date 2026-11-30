using NUnit.Framework;
using Sightless.Player;
using UnityEngine;

namespace Sightless.Tests.Player
{
    /// <summary>
    /// DEV-03: one-way platforms (land from above, pass from below and from the side, drop
    /// through, GDD 2.1 and 2.9), using the Disciple's 0.6 × 1.6 u collider against fake
    /// static boxes. Positions are collider centres.
    /// </summary>
    public class KinematicMover2DOneWayTests
    {
        private static readonly Vector2 SIZE = new Vector2(0.6f, 1.6f);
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
