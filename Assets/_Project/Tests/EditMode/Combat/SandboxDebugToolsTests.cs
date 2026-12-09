using NUnit.Framework;
using Sightless.Combat;
using UnityEngine;

namespace Sightless.Tests.Combat
{
    /// <summary>
    /// DEV-07 S1, sandbox-only tools: F2 forces the next correct answer to Partial (real Partials are 30 ms wide),
    /// and the Strike's reach box shows the phases (bright in Active, Counter in its own colour).
    /// </summary>
    public class SandboxDebugToolsTests
    {
        private const double T = 10.0;
        private const int DAMAGE = 20;
        private static readonly AttackSpec SABER = new AttackSpec("Saber", CombatResponse.Parry, DAMAGE);
        private static readonly Color ACTIVE = Color.yellow;
        private static readonly Color COUNTER = Color.cyan;
        private static readonly Color WIND = Color.gray;

        private FakeClock _clock;
        private CombatResolver _resolver;

        [SetUp]
        public void SetUp()
        {
            _clock = new FakeClock(T - 1.0);
            _resolver = new CombatResolver(_clock, JudgementWindows.GddDefault);
        }

        private JudgementRecord Press(CombatResponse response, CombatSide facing, double t)
        {
            _clock.Now = t;
            return _resolver.Submit(response, facing, t);
        }

        [Test]
        public void ForceNextPartial_OnTimeAnswer_IsPartialOnce()
        {
            _resolver.ForceNextPartial = true;
            _resolver.RegisterAttack(SABER, CombatSide.Left, T);

            Assert.AreEqual(CombatResult.Partial, Press(CombatResponse.Parry, CombatSide.Left, T).Result);
            Assert.IsFalse(_resolver.ForceNextPartial, "used up");

            _resolver.RegisterAttack(SABER, CombatSide.Left, T + 2.0);
            Assert.AreEqual(CombatResult.Perfect, Press(CombatResponse.Parry, CombatSide.Left, T + 2.0).Result);
        }

        [Test]
        public void ForceNextPartial_WrongAnswer_StaysAHit_AndStaysArmed()
        {
            _resolver.ForceNextPartial = true;
            _resolver.RegisterAttack(SABER, CombatSide.Left, T);

            JudgementRecord r = Press(CombatResponse.Parry, CombatSide.Right, T);

            Assert.AreEqual(CombatResult.Hit, r.Result);
            Assert.AreEqual(HitReason.WrongSide, r.Reason);
            Assert.IsTrue(_resolver.ForceNextPartial);
        }

        [Test]
        public void ForceNextPartial_NoAttack_IsAWhiff_AndStaysArmed()
        {
            _resolver.ForceNextPartial = true;
            Assert.AreEqual(CombatResult.Whiff, Press(CombatResponse.Parry, CombatSide.Left, T).Result);
            Assert.IsTrue(_resolver.ForceNextPartial);
        }

        [TestCase(StrikePhase.Idle, StrikeKind.Combo, false)]
        [TestCase(StrikePhase.Startup, StrikeKind.Combo, true)]
        [TestCase(StrikePhase.Recovery, StrikeKind.Counter, true)]
        public void StrikeBox_HiddenWhenIdle_DimOutsideActive(StrikePhase phase, StrikeKind kind, bool visible)
        {
            Color? c = StrikeDebugVisual.ColorFor(phase, kind, ACTIVE, COUNTER, WIND);
            Assert.AreEqual(visible, c.HasValue);
            if (visible) Assert.AreEqual(WIND, c.Value);
        }

        [Test]
        public void StrikeBox_Active_CounterHasItsOwnColour()
        {
            Assert.AreEqual(ACTIVE, StrikeDebugVisual.ColorFor(StrikePhase.Active, StrikeKind.Combo, ACTIVE, COUNTER, WIND));
            Assert.AreEqual(ACTIVE, StrikeDebugVisual.ColorFor(StrikePhase.Active, StrikeKind.Air, ACTIVE, COUNTER, WIND));
            Assert.AreEqual(COUNTER, StrikeDebugVisual.ColorFor(StrikePhase.Active, StrikeKind.Counter, ACTIVE, COUNTER, WIND));
        }

        [Test]
        public void StrikeBox_CoversTheReachInFront()
        {
            StrikeDebugVisual.BoxFor(new Vector2(1f, 0f), -1, 1.5f, 2f, out Vector2 center, out Vector2 size);
            Assert.AreEqual(new Vector2(0.25f, 1f), center);
            Assert.AreEqual(new Vector2(1.5f, 2f), size);
        }
    }
}
