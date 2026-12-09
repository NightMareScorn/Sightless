using System.Collections.Generic;
using NUnit.Framework;
using Sightless.Combat;
using Sightless.Player;
using UnityEngine;

namespace Sightless.Tests.Combat
{
    /// <summary>
    /// DEV-07 S2 (GDD 2.2): a Dodge pressed while the Dodge cannot start (cooldown, or a roll already running) is
    /// not an answer. It is not sent to the resolver, so the attack coming lands as a Hit.
    /// </summary>
    public class DodgeCooldownTests
    {
        private const float DT = 1f / 60f;
        private const int ROLL_STEPS = 18;      // 0.3 s
        private const int COOLDOWN_STEPS = 21;  // 0.35 s
        private const double T = 10.0;
        private const int DAMAGE = 20;

        private PlayerMovementConfig _config;
        private PlayerMovementModel _model;
        private Vector2 _pos;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<PlayerMovementConfig>();
            _model = new PlayerMovementModel(_config);
            _model.ResetState(grounded: true);
            _pos = Vector2.zero;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_config);

        private void Step(bool dodge = false, bool grounded = true)
        {
            Vector2 d = _model.Tick(new MovementInput { DodgePressed = dodge }, DT);
            _pos += d;
            if (grounded) _pos.y = 0f;
            _model.ApplyCollisions(new MoveResult { Position = _pos, Grounded = grounded });
        }

        /// <summary>Rolls, then steps until the roll has ended and the cooldown just started.</summary>
        private void RollToCooldownStart()
        {
            Step(dodge: true);
            for (int i = 1; i < ROLL_STEPS; i++) Step();
            Step(); // the roll ends at the start of this step
        }

        [Test]
        public void CanStartDodge_Idle_IsTrue()
        {
            Assert.IsTrue(_model.CanStartDodge);
        }

        [Test]
        public void CanStartDodge_DuringRoll_IsFalse()
        {
            Step(dodge: true);
            Assert.AreEqual(MovementAction.Roll, _model.CurrentAction);
            Assert.IsFalse(_model.CanStartDodge);
        }

        [Test]
        public void CanStartDodge_DuringCooldown_IsFalse_ThenTrueWhenItEnds()
        {
            RollToCooldownStart();
            Assert.Greater(_model.DodgeCooldownRemaining, 0f);
            Assert.IsFalse(_model.CanStartDodge, "cooling down");

            for (int i = 0; i < COOLDOWN_STEPS; i++) Step();
            Assert.IsTrue(_model.CanStartDodge, "cooldown over");
        }

        [Test]
        public void CanStartDodge_InAirAfterTheAirDash_IsFalse()
        {
            _model.ResetState(grounded: false);
            _pos = new Vector2(0f, 50f);
            Assert.IsTrue(_model.CanStartDodge, "one air-dash left");

            Step(dodge: true, grounded: false);
            for (int i = 0; i < 40; i++) Step(grounded: false); // dash over, cooldown over, still airborne

            Assert.AreEqual(0, _model.AirDashesRemaining);
            Assert.IsFalse(_model.CanStartDodge);
        }

        [Test]
        public void CountsAsAnswer_DodgeThatCannotStart_IsFalse_OtherResponsesAlwaysCount()
        {
            Assert.IsFalse(PlayerCombatInput.CountsAsAnswer(CombatResponse.Dodge, dodgeCanStart: false));
            Assert.IsTrue(PlayerCombatInput.CountsAsAnswer(CombatResponse.Dodge, dodgeCanStart: true));
            Assert.IsTrue(PlayerCombatInput.CountsAsAnswer(CombatResponse.Parry, dodgeCanStart: false));
            Assert.IsTrue(PlayerCombatInput.CountsAsAnswer(CombatResponse.Strike, dodgeCanStart: false));
        }

        [Test]
        public void DodgeOnTimeDuringCooldown_IsNotSubmitted_SpearLandsAsHit()
        {
            // Arrange: a Spear at T, the player in Dodge cooldown pressing exactly on time.
            var clock = new FakeClock(T - 1.0);
            var resolver = new CombatResolver(clock, JudgementWindows.GddDefault);
            var judged = new List<JudgementRecord>();
            resolver.Judged += r => judged.Add(r);
            resolver.RegisterAttack(new AttackSpec("Spear", CombatResponse.Dodge, DAMAGE, requiresFacing: false),
                CombatSide.Right, T);
            RollToCooldownStart();

            // Act: the glue's rule decides whether the press reaches the resolver.
            clock.Now = T;
            if (PlayerCombatInput.CountsAsAnswer(CombatResponse.Dodge, _model.CanStartDodge))
                resolver.Submit(CombatResponse.Dodge, CombatSide.Right, T);
            clock.Now = T + 0.2;
            resolver.Tick();

            // Assert
            Assert.AreEqual(1, judged.Count);
            Assert.AreEqual(CombatResult.Hit, judged[0].Result);
            Assert.AreEqual(HitReason.Unanswered, judged[0].Reason);
        }
    }
}
