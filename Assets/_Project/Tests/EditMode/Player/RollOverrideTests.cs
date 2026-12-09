using NUnit.Framework;
using Sightless.Player;
using UnityEngine;

namespace Sightless.Tests.Player
{
    /// <summary>
    /// DEV-07, user decision Q5-A: a Perfect Dodge against the Spear sends the roll toward the Spearman and far
    /// enough to come out behind it — max(4, |dx| + both half widths + 0.5) — in the usual 0.3 s. The air-dash
    /// is never changed.
    /// </summary>
    public class RollOverrideTests
    {
        private const float DT = 1f / 60f;
        private const int ROLL_STEPS = 18; // 0.3 s
        private const float PLAYER_HALF = 0.3f;
        private const float SPEAR_HALF = 0.4f;
        private const float MARGIN = 0.5f;

        private PlayerMovementConfig _config;
        private PlayerMovementModel _model;
        private float _x;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<PlayerMovementConfig>();
            _model = new PlayerMovementModel(_config);
            _model.ResetState(grounded: true);
            _x = 0f;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_config);

        private void Step(bool dodge = false, bool grounded = true)
        {
            Vector2 d = _model.Tick(new MovementInput { DodgePressed = dodge }, DT);
            _x += d.x;
            _model.ApplyCollisions(new MoveResult { Position = new Vector2(_x, 0f), Grounded = grounded });
        }

        private const float MAX_PULL = 4f; // GDD 5.6 (DEV-07 S3)

        [TestCase(1, 1.5f, true)]    // rolling right toward a Spearman 1.5 u to the right
        [TestCase(-1, -3f, true)]    // toward, on the left
        [TestCase(1, 4f, true)]      // exactly 4 u: still pulls
        [TestCase(-1, 1.5f, false)]  // rolling away
        [TestCase(1, -3f, false)]    // away, the other side
        [TestCase(1, 4.5f, false)]   // toward but farther than 4 u
        [TestCase(-1, -6f, false)]
        public void ShouldDodgeThrough_OnlyTowardAndWithin4Units(int rollDirection, float dx, bool expected)
        {
            Assert.AreEqual(expected, PlayerMovementModel.ShouldDodgeThrough(rollDirection, dx, MAX_PULL));
        }

        [Test]
        public void DodgeDirectionFor_HeldInputWins_ElseFacing_ElseTheRollJustStarted()
        {
            Assert.AreEqual(1, _model.DodgeDirectionFor(0f), "facing right by default");
            Assert.AreEqual(-1, _model.DodgeDirectionFor(-1f), "held left");

            _model.Tick(new MovementInput { MoveX = -1f, DodgePressed = true }, DT); // roll to the left starts
            Assert.AreEqual(MovementAction.Roll, _model.CurrentAction);
            Assert.AreEqual(-1, _model.DodgeDirectionFor(1f), "the roll that just started keeps its direction");
        }

        [TestCase(3f, 4.2f)]   // spec D: Spearman 3 u away → 3 + 0.3 + 0.4 + 0.5
        [TestCase(1f, 4f)]     // close: the normal 4 u roll already gets behind
        [TestCase(-3.5f, 4.7f)]
        public void DodgeThroughDistance_IsAtLeastTheRoll_AndClearsTheEnemy(float dx, float expected)
        {
            float d = PlayerMovementModel.DodgeThroughDistance(dx, PLAYER_HALF, SPEAR_HALF, MARGIN, _config.RollDistance);
            Assert.AreEqual(expected, d, 1e-4f);
        }

        [Test]
        public void OverrideBeforeTheRoll_SetsDirectionAndDistance_InTheSameTime()
        {
            // Arrange: facing right, the Spearman is on the left, 3 u away.
            float distance = PlayerMovementModel.DodgeThroughDistance(-3f, PLAYER_HALF, SPEAR_HALF, MARGIN, _config.RollDistance);
            _model.RequestRollOverride(-1, distance);

            // Act
            Step(dodge: true);
            for (int i = 1; i < ROLL_STEPS; i++) Step();

            // Assert
            Assert.AreEqual(-distance, _x, 1e-3f);
            Assert.AreEqual(-1, _model.FacingDirection);
            Step();
            Assert.AreEqual(MovementAction.None, _model.CurrentAction, "the roll still lasts 0.3 s");
        }

        [Test]
        public void OverrideJustAfterTheRollStarted_StillAppliesFromThere()
        {
            Step(dodge: true); // rolls right (facing)
            float start = _x;
            float distance = 4.2f;

            _model.RequestRollOverride(-1, distance);
            for (int i = 1; i < ROLL_STEPS; i++) Step();

            Assert.AreEqual(start - distance, _x, 1e-3f);
        }

        [Test]
        public void OverrideWithoutADodge_IsDroppedAfterOneStep()
        {
            _model.RequestRollOverride(-1, 6f);
            Step();
            Step(dodge: true);

            Assert.AreEqual(_config.RollSpeed, _model.CurrentRollSpeed, 1e-4f);
            Assert.Greater(_model.Velocity.x, 0f, "a later roll goes the normal way");
        }

        [Test]
        public void ShortOverride_NeverSlowsTheRoll()
        {
            _model.RequestRollOverride(1, 1f);
            Step(dodge: true);
            Assert.AreEqual(_config.RollSpeed, _model.CurrentRollSpeed, 1e-4f);
        }

        [Test]
        public void AirDash_IsNotOverridden()
        {
            _model.ResetState(grounded: false);
            _model.RequestRollOverride(-1, 6f);
            Step(dodge: true, grounded: false);

            Assert.AreEqual(MovementAction.AirDash, _model.CurrentAction);
            Assert.AreEqual(_config.AirDashSpeed, _model.Velocity.x, 1e-4f);
        }
    }
}
