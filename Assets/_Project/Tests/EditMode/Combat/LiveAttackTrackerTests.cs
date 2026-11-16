using System.Collections.Generic;
using NUnit.Framework;
using Sightless.Combat;
using Sightless.Enemies;

namespace Sightless.Tests.Combat
{
    /// <summary>
    /// DEV-05 bug fix: the Saber Bandit's live-slash bookkeeping. A Whiff (early press) carries the
    /// attack it was early for; that slash must stay live. Wired to a real CombatResolver.
    /// Combo: slash A at T, slash B at T + 0.35 (GD-08 draft).
    /// </summary>
    public class LiveAttackTrackerTests
    {
        private const double T = 10.0;
        private const double COMBO_GAP = 0.35;
        private const double LEAD = 1.0;
        private const double GRACE = 0.05;
        private const double LOCKOUT = 0.12;
        private const double EARLY_PRESS = T - 0.32;            // after Tell 1, before the window
        private const double REPRESS = EARLY_PRESS + LOCKOUT;   // Δ = 0.200 → Perfect

        private static readonly AttackSpec SABER = new AttackSpec("Saber", CombatResponse.Parry, 20);

        private FakeClock _clock;
        private CombatResolver _resolver;
        private LiveAttackTracker<string> _live;
        private IncomingAttack _slashA;
        private IncomingAttack _slashB;
        private readonly object _bandit = new object();

        [SetUp]
        public void SetUp()
        {
            _clock = new FakeClock(T - 2.0);
            _resolver = new CombatResolver(_clock, JudgementWindows.GddDefault, GRACE, LOCKOUT);
            _live = new LiveAttackTracker<string>();
            _resolver.Judged += r => { if (ReferenceEquals(r.Source, _bandit)) _live.OnJudged(r); };

            _slashA = _resolver.RegisterAttack(SABER, CombatSide.Left, T, LEAD, _bandit);
            _slashB = _resolver.RegisterAttack(SABER, CombatSide.Left, T + COMBO_GAP, LEAD, _bandit);
            _live.Add(_slashA, "A");
            _live.Add(_slashB, "B");
        }

        private JudgementRecord Parry(double t)
        {
            _clock.Now = t;
            return _resolver.Submit(CombatResponse.Parry, CombatSide.Left, t);
        }

        [Test]
        public void EarlyPress_Whiff_KeepsSlashLive()
        {
            JudgementRecord early = Parry(EARLY_PRESS);

            Assert.AreEqual(CombatResult.Whiff, early.Result);
            Assert.AreSame(_slashA, early.Attack, "the whiff carries the slash it was early for");
            Assert.IsTrue(_live.Contains(_slashA), "a whiff must not end the slash");
            Assert.AreEqual(2, _live.Count);
        }

        [Test]
        public void RePressInWindow_Perfect_EndsOnlyThatSlash()
        {
            Parry(EARLY_PRESS);

            JudgementRecord perfect = Parry(REPRESS);

            Assert.AreEqual(CombatResult.Perfect, perfect.Result);
            Assert.AreSame(_slashA, perfect.Attack);
            Assert.IsFalse(_live.Contains(_slashA));
            Assert.IsTrue(_live.Contains(_slashB));
        }

        [Test]
        public void StaggerAfterPerfect_CancelsTheRemainingComboSlash()
        {
            Parry(EARLY_PRESS);
            Parry(REPRESS);
            var cancelled = new List<string>();

            bool interrupted = _live.CancelAll((a, name) =>
            {
                cancelled.Add(name);
                _resolver.CancelAttack(a);
            });

            Assert.IsTrue(interrupted, "the combo still had slash B, so the stagger interrupts it");
            CollectionAssert.AreEqual(new[] { "B" }, cancelled);
            Assert.IsTrue(_slashB.IsCancelled);
            Assert.IsFalse(_slashA.IsCancelled, "slash A was parried, not cancelled");
            Assert.AreEqual(0, _resolver.PendingAttacks.Count);
            Assert.AreEqual(0, _live.Count);
        }

        [Test]
        public void CancelAfterWhiff_StillCancelsTheWhiffedSlash()
        {
            // Bandit disabled or killed right after an early press: the whiffed slash must not
            // stay pending in the resolver and land on the player.
            Parry(EARLY_PRESS);
            var cancelled = new List<string>();

            _live.CancelAll((a, name) =>
            {
                cancelled.Add(name);
                _resolver.CancelAttack(a);
            });

            CollectionAssert.AreEqual(new[] { "A", "B" }, cancelled);
            Assert.IsTrue(_slashA.IsCancelled);
            Assert.AreEqual(0, _resolver.PendingAttacks.Count);
        }

        [TestCase(CombatResult.Perfect, true)]
        [TestCase(CombatResult.Partial, true)]
        [TestCase(CombatResult.Hit, true)]
        [TestCase(CombatResult.Whiff, false)]
        [TestCase(CombatResult.Ignored, false)]
        public void EndsAttack_OnlyForRealResults(CombatResult result, bool expected)
        {
            Assert.AreEqual(expected, LiveAttackTracker<string>.EndsAttack(result));
        }
    }
}
