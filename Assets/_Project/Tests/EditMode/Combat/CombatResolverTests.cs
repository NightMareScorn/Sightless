using System.Collections.Generic;
using NUnit.Framework;
using Sightless.Combat;
using UnityEngine;

namespace Sightless.Tests.Combat
{
    /// <summary>
    /// TEST-02 / DEV-05: CombatResolver against GDD 2.3 (correct response and side) and GDD 2.4
    /// (windows, no penalty without an attack, anti-mash), driven by press timestamps and a fake clock.
    /// T (active) is 10 s; press times are T - Δ.
    /// </summary>
    public class CombatResolverTests
    {
        private const double T = 10.0;
        private const double WINDOW = 0.220;
        private const double PARTIAL_EXTENSION = 0.030;
        private const double LATE_TOLERANCE = 0.033;
        private const double MASH_INTERVAL = 0.3;
        private const double MASH_SCALE = 0.5;
        private const double GRACE = 0.05;
        private const double ONE_MS = 0.001;
        private const int SABER_DAMAGE = 20;
        private const double LOCKOUT = 0.12;       // user decision on DEV-05 (CombatJudgementConfig default)

        private static readonly AttackSpec SABER = new AttackSpec("Saber", CombatResponse.Parry, SABER_DAMAGE);
        private FakeClock _clock;
        private CombatResolver _resolver;
        private List<JudgementRecord> _judged;

        [SetUp]
        public void SetUp()
        {
            _clock = new FakeClock(T - 1.0);
            var windows = new JudgementWindows(WINDOW, PARTIAL_EXTENSION, LATE_TOLERANCE, MASH_INTERVAL, MASH_SCALE);
            _resolver = new CombatResolver(_clock, windows, GRACE, LOCKOUT);
            _judged = new List<JudgementRecord>();
            _resolver.Judged += r => _judged.Add(r);
        }

        private IncomingAttack SaberFromLeft() => _resolver.RegisterAttack(SABER, CombatSide.Left, T);

        private JudgementRecord Parry(CombatSide facing, double pressTime)
        {
            _clock.Now = pressTime;
            return _resolver.Submit(CombatResponse.Parry, facing, pressTime);
        }

        // ---------- windows through Submit ----------

        [Test]
        public void Parry_OnTime_IsPerfect()
        {
            SaberFromLeft();
            JudgementRecord r = Parry(CombatSide.Left, T);
            Assert.AreEqual(CombatResult.Perfect, r.Result);
            Assert.AreEqual(0, r.DeltaMs);
            Assert.AreEqual(0, _resolver.PendingAttacks.Count);
        }

        [Test]
        public void Parry_AtPerfectEarlyEdge_IsPerfect()
        {
            SaberFromLeft();
            Assert.AreEqual(CombatResult.Perfect, Parry(CombatSide.Left, T - WINDOW).Result);
        }

        [Test]
        public void Parry_OneMsBeforePerfectWindow_IsPartial()
        {
            SaberFromLeft();
            Assert.AreEqual(CombatResult.Partial, Parry(CombatSide.Left, T - WINDOW - ONE_MS).Result);
        }

        [Test]
        public void Parry_AtPartialEdge_IsPartial()
        {
            SaberFromLeft();
            Assert.AreEqual(CombatResult.Partial, Parry(CombatSide.Left, T - WINDOW - PARTIAL_EXTENSION).Result);
        }

        [Test]
        public void Parry_AtLateEdge_IsPerfect()
        {
            SaberFromLeft();
            Assert.AreEqual(CombatResult.Perfect, Parry(CombatSide.Left, T + LATE_TOLERANCE).Result);
        }

        [Test]
        public void Parry_OneMsTooLate_IsHitTooLate()
        {
            SaberFromLeft();
            Parry(CombatSide.Left, T + LATE_TOLERANCE + ONE_MS);
            Assert.AreEqual(1, _judged.CountWhere(r => r.Result == CombatResult.Hit && r.Reason == HitReason.TooLate));
            Assert.AreEqual(0, _resolver.PendingAttacks.Count);
        }

        [Test]
        public void Parry_OneMsTooEarly_IsWhiffThenHitTooEarly()
        {
            SaberFromLeft();
            JudgementRecord press = Parry(CombatSide.Left, T - WINDOW - PARTIAL_EXTENSION - ONE_MS);
            Assert.AreEqual(CombatResult.Whiff, press.Result);
            Assert.AreEqual(1, _resolver.PendingAttacks.Count, "a too-early press must not consume the attack");

            _clock.Now = T + LATE_TOLERANCE + GRACE + ONE_MS;
            _resolver.Tick();
            JudgementRecord last = _judged[_judged.Count - 1];
            Assert.AreEqual(CombatResult.Hit, last.Result);
            Assert.AreEqual(HitReason.TooEarly, last.Reason);
        }

        [Test]
        public void AudioOffset_IsSubtractedFromPressTime()
        {
            _resolver.AudioOffsetSeconds = 0.05;
            SaberFromLeft();
            // Raw press 83 ms late; perceived 33 ms late → still Perfect.
            Assert.AreEqual(CombatResult.Perfect, Parry(CombatSide.Left, T + LATE_TOLERANCE + 0.05).Result);
        }

        // ---------- response and side (GDD 2.3) ----------

        [Test]
        public void Parry_FacingWrongSide_IsHitWrongSide()
        {
            SaberFromLeft();
            JudgementRecord r = Parry(CombatSide.Right, T);
            Assert.AreEqual(CombatResult.Hit, r.Result);
            Assert.AreEqual(HitReason.WrongSide, r.Reason);
        }

        // ---------- DEV-28: only the Parry answers an ordinary attack ----------

        private static readonly AttackSpec SPEAR = new AttackSpec("Spear", CombatResponse.Parry, SABER_DAMAGE);
        private static readonly AttackSpec DARTS = new AttackSpec("Darts", CombatResponse.Parry, SABER_DAMAGE);
        /// <summary>A dangerous attack (the boss, DEV-15): only a Dodge answers it.</summary>
        private static readonly AttackSpec DANGEROUS =
            new AttackSpec("Heavy", CombatResponse.Dodge, 40, requiresFacing: false);

        private static AttackSpec SpecNamed(string name) =>
            name == "Spear" ? SPEAR : name == "Darts" ? DARTS : SABER;

        [TestCase("Saber", 0.0, CombatResult.Perfect)]
        [TestCase("Spear", 0.0, CombatResult.Perfect)]
        [TestCase("Darts", 0.0, CombatResult.Perfect)]
        [TestCase("Saber", WINDOW + PARTIAL_EXTENSION, CombatResult.Partial)]
        [TestCase("Spear", WINDOW + PARTIAL_EXTENSION, CombatResult.Partial)]
        [TestCase("Darts", WINDOW + PARTIAL_EXTENSION, CombatResult.Partial)]
        public void ParryFacingTheAttacker_AnswersEveryOrdinaryAttack(string attack, double delta, CombatResult expected)
        {
            // Arrange
            _resolver.RegisterAttack(SpecNamed(attack), CombatSide.Left, T);

            // Act
            JudgementRecord r = Parry(CombatSide.Left, T - delta);

            // Assert
            Assert.AreEqual(expected, r.Result);
        }

        [TestCase("Saber")]
        [TestCase("Spear")]
        [TestCase("Darts")]
        public void ParryFacingAway_IsHitWrongSide_ForEveryOrdinaryAttack(string attack)
        {
            _resolver.RegisterAttack(SpecNamed(attack), CombatSide.Left, T);

            JudgementRecord r = Parry(CombatSide.Right, T);

            Assert.AreEqual(CombatResult.Hit, r.Result);
            Assert.AreEqual(HitReason.WrongSide, r.Reason);
        }

        [TestCase(CombatResponse.Dodge)]
        [TestCase(CombatResponse.Strike)]
        public void DodgeOrStrike_InTheWindow_IsNotJudged_TheAttackKeepsComing(CombatResponse response)
        {
            // Arrange
            SaberFromLeft();
            _clock.Now = T;

            // Act
            JudgementRecord r = _resolver.Submit(response, CombatSide.Left, T);

            // Assert
            Assert.AreEqual(CombatResult.Whiff, r.Result);
            Assert.IsNull(r.Attack, "a press that answers nothing carries no attack");
            Assert.AreEqual(1, _resolver.PendingAttacks.Count, "the attack is not swallowed");
            Assert.AreEqual(0, _judged.CountWhere(x => x.Result == CombatResult.Hit));
        }

        [TestCase(CombatResponse.Dodge)]
        [TestCase(CombatResponse.Strike)]
        public void DodgeOrStrike_ThenAParryOnTime_IsPerfect(CombatResponse response)
        {
            // Arrange
            SaberFromLeft();
            _clock.Now = T - 0.1;
            _resolver.Submit(response, CombatSide.Left, T - 0.1);

            // Act
            JudgementRecord r = Parry(CombatSide.Left, T);

            // Assert
            Assert.AreEqual(CombatResult.Perfect, r.Result);
            Assert.IsFalse(r.Mashed);
        }

        [Test]
        public void Dodge_StillInReachAtT_LandsAsHitUnanswered()
        {
            // Arrange
            _resolver.RegisterAttack(SABER, CombatSide.Left, T, 1.0, null, () => true);
            _clock.Now = T - 0.1;
            _resolver.Submit(CombatResponse.Dodge, CombatSide.Left, T - 0.1);

            // Act
            _clock.Now = T;
            _resolver.Tick();
            _clock.Now = T + LATE_TOLERANCE + GRACE + ONE_MS;
            _resolver.Tick();

            // Assert
            Assert.AreEqual(1, _judged.CountWhere(x => x.Result == CombatResult.Hit && x.Reason == HitReason.Unanswered));
        }

        [Test]
        public void Dodge_OutOfReachAtT_IsAMissForBoth()
        {
            // Arrange: the roll carries the player out of reach by T.
            bool inReach = true;
            _resolver.RegisterAttack(SABER, CombatSide.Left, T, 1.0, null, () => inReach);
            _clock.Now = T - 0.2;
            _resolver.Submit(CombatResponse.Dodge, CombatSide.Left, T - 0.2);
            inReach = false;

            // Act
            _clock.Now = T;
            _resolver.Tick();

            // Assert
            Assert.AreEqual(1, _judged.CountWhere(x => x.Result == CombatResult.Miss));
            Assert.AreEqual(0, _judged.CountWhere(x => x.Result == CombatResult.Hit));
        }

        [TestCase(CombatResponse.Dodge)]
        [TestCase(CombatResponse.Strike)]
        public void DodgeOrStrike_TooEarly_LocksNothingOut(CombatResponse response)
        {
            // Arrange: Tell 1 heard (lead 1 s).
            _resolver.RegisterAttack(SABER, CombatSide.Left, T, 1.0);
            double early = T - 0.5;
            _clock.Now = early;

            // Act
            JudgementRecord r = _resolver.Submit(response, CombatSide.Left, early);

            // Assert
            Assert.IsNull(r.Attack);
            Assert.AreEqual(double.NegativeInfinity, _resolver.LockedUntil(response));
            Assert.AreEqual(double.NegativeInfinity, _resolver.LockedUntil(CombatResponse.Parry));
        }

        [Test]
        public void Strike_LateForAParryAttack_DoesNotLandIt()
        {
            SaberFromLeft();
            _clock.Now = T + LATE_TOLERANCE + ONE_MS;

            _resolver.Submit(CombatResponse.Strike, CombatSide.Left, T + LATE_TOLERANCE + ONE_MS);

            Assert.AreEqual(0, _judged.CountWhere(x => x.Result == CombatResult.Hit));
            Assert.AreEqual(1, _resolver.PendingAttacks.Count);
        }

        // ---------- the dangerous attack (DEV-15 boss): the Dodge path stays alive ----------

        [TestCase(CombatSide.Right, 0.0, CombatResult.Perfect)]
        [TestCase(CombatSide.Left, 0.0, CombatResult.Perfect)]
        [TestCase(CombatSide.Left, WINDOW + PARTIAL_EXTENSION, CombatResult.Partial)]
        public void Dangerous_Dodge_IsJudgedByTheWindows(CombatSide facing, double delta, CombatResult expected)
        {
            _resolver.RegisterAttack(DANGEROUS, CombatSide.Right, T);
            _clock.Now = T - delta;

            JudgementRecord r = _resolver.Submit(CombatResponse.Dodge, facing, T - delta);

            Assert.AreEqual(expected, r.Result);
        }

        [Test]
        public void Dangerous_Parry_IsHitWrongResponse()
        {
            _resolver.RegisterAttack(DANGEROUS, CombatSide.Right, T);

            JudgementRecord r = Parry(CombatSide.Right, T);

            Assert.AreEqual(CombatResult.Hit, r.Result);
            Assert.AreEqual(HitReason.WrongResponse, r.Reason);
        }

        [Test]
        public void Dangerous_Strike_IsNotJudged()
        {
            _resolver.RegisterAttack(DANGEROUS, CombatSide.Right, T);
            _clock.Now = T;

            JudgementRecord r = _resolver.Submit(CombatResponse.Strike, CombatSide.Right, T);

            Assert.AreEqual(CombatResult.Whiff, r.Result);
            Assert.AreEqual(1, _resolver.PendingAttacks.Count);
        }

        [Test]
        public void Dangerous_DodgeTooEarly_LocksTheDodgeOut()
        {
            _resolver.RegisterAttack(DANGEROUS, CombatSide.Right, T, 1.0);
            double early = T - 0.5;
            _clock.Now = early;

            JudgementRecord r = _resolver.Submit(CombatResponse.Dodge, CombatSide.Right, early);

            Assert.AreEqual(CombatResult.Whiff, r.Result);
            Assert.AreEqual(early + LOCKOUT, _resolver.LockedUntil(CombatResponse.Dodge), 1e-9);
        }

        [Test]
        public void TwoSides_PressPicksTheAttackItAnswers()
        {
            IncomingAttack left = SaberFromLeft();
            IncomingAttack right = _resolver.RegisterAttack(SABER, CombatSide.Right, T + 0.25); // GDD 2.8: ≥ 0.25 s apart
            JudgementRecord r = Parry(CombatSide.Right, T);
            Assert.AreSame(right, r.Attack);
            Assert.AreEqual(CombatResult.Partial, r.Result); // Δ = 0.25 = window + extension
            Assert.IsFalse(left.IsResolved);
        }

        // ---------- no attack: no effect (GDD 2.4) ----------

        [Test]
        public void Press_WithNoAttack_IsWhiffWithNoPenalty()
        {
            JudgementRecord r = Parry(CombatSide.Left, 5.0);
            Assert.AreEqual(CombatResult.Whiff, r.Result);
            Assert.IsNull(r.Attack);
            Assert.AreEqual(0, _judged.CountWhere(x => x.Result == CombatResult.Hit));

            // A later attack is judged normally (5 s later: no mash either).
            SaberFromLeft();
            Assert.AreEqual(CombatResult.Perfect, Parry(CombatSide.Left, T).Result);
        }

        [Test]
        public void Press_AfterAttackResolved_IsWhiff()
        {
            SaberFromLeft();
            Parry(CombatSide.Left, T);
            Assert.AreEqual(CombatResult.Whiff, Parry(CombatSide.Left, T + 0.01).Result);
        }

        [Test]
        public void CancelledAttack_CannotBeJudged()
        {
            IncomingAttack a = SaberFromLeft();
            Assert.IsTrue(_resolver.CancelAttack(a));
            Assert.AreEqual(CombatResult.Whiff, Parry(CombatSide.Left, T).Result);
        }

        // ---------- unanswered ----------

        [Test]
        public void Tick_AtExpiryEdge_KeepsAttackPending()
        {
            SaberFromLeft();
            _clock.Now = T + LATE_TOLERANCE + GRACE;
            _resolver.Tick();
            Assert.AreEqual(1, _resolver.PendingAttacks.Count);
        }

        [Test]
        public void Tick_PastExpiry_IsHitUnanswered()
        {
            SaberFromLeft();
            _clock.Now = T + LATE_TOLERANCE + GRACE + ONE_MS;
            _resolver.Tick();
            Assert.AreEqual(1, _judged.Count);
            Assert.AreEqual(CombatResult.Hit, _judged[0].Result);
            Assert.AreEqual(HitReason.Unanswered, _judged[0].Reason);
            Assert.AreEqual(SABER_DAMAGE, _judged[0].Attack.Spec.Damage);
        }

        // ---------- anti-mash (GDD 2.4) ----------

        [Test]
        public void SecondParryWithinMashInterval_HalvesPerfectWindow()
        {
            // No lockout involved: an on-time Perfect on a first attack, then a second Parry 0.1 s
            // later (an early press would start a lockout, and the press after it is exempt).
            double first = T - 0.25;
            _resolver.RegisterAttack(SABER, CombatSide.Left, first);
            SaberFromLeft();
            Parry(CombatSide.Left, first);                  // Δ 0 on the first attack → Perfect
            double second = T - 0.15;                       // Δ 150 ms: Perfect normally, > 110 ms halved window
            JudgementRecord r = Parry(CombatSide.Left, second);
            Assert.IsTrue(r.Mashed);
            Assert.AreEqual(CombatResult.Partial, r.Result);
        }

        // ---------- anti-mash: the Parry only (DEV-28) ----------

        [Test]
        public void StrikeSpam_BeforeAParry_DoesNotHalveItsPerfectWindow()
        {
            // Arrange: Strikes 0.1 s apart (a combo) right before an on-time Parry.
            SaberFromLeft();
            foreach (double t in new[] { T - 0.45, T - 0.35, T - 0.25 })
            {
                _clock.Now = t;
                _resolver.Submit(CombatResponse.Strike, CombatSide.Left, t);
            }

            // Act: Δ 150 ms is Perfect normally, beyond the halved 110 ms.
            JudgementRecord r = Parry(CombatSide.Left, T - 0.15);

            // Assert
            Assert.IsFalse(r.Mashed);
            Assert.AreEqual(CombatResult.Perfect, r.Result);
        }

        [TestCase(CombatResponse.Parry, true)]
        [TestCase(CombatResponse.Strike, false)]
        [TestCase(CombatResponse.Dodge, false)]
        public void MashCheck_ParryOnly(CombatResponse response, bool expected)
        {
            Assert.AreEqual(expected, CombatResolver.IsMashChecked(response));
        }

        [Test]
        public void SecondParryExactlyMashIntervalLater_IsNotMashed()
        {
            SaberFromLeft();
            double second = T - 0.15;
            Parry(CombatSide.Left, second - MASH_INTERVAL);
            JudgementRecord r = Parry(CombatSide.Left, second);
            Assert.IsFalse(r.Mashed);
            Assert.AreEqual(CombatResult.Perfect, r.Result);
        }
    }

    /// <summary>
    /// User decision on DEV-05: an early press (Tell 1 heard, window not open) is a Whiff that locks that
    /// response out for EarlyPressLockoutSeconds; presses inside the lockout are ignored; the first press
    /// at or after the lockout end is judged normally against the same attack.
    /// </summary>
    public class EarlyPressLockoutTests
    {
        private const double T = 10.0;
        private const double WINDOW = 0.220;
        private const double PARTIAL_EXTENSION = 0.030;
        private const double LATE_TOLERANCE = 0.033;
        private const double MASH_INTERVAL = 0.3;
        private const double MASH_SCALE = 0.5;
        private const double GRACE = 0.05;
        private const double LOCKOUT = 0.12;
        private const double LONG_LOCKOUT = 0.5;
        private const double LEAD = 1.0;
        private const double WINDOW_OPEN = WINDOW + PARTIAL_EXTENSION;
        private const double ONE_MS = 0.001;
        private const double EARLY_PRESS = T - WINDOW_OPEN - ONE_MS; // window-open minus epsilon

        private static readonly AttackSpec SABER = new AttackSpec("Saber", CombatResponse.Parry, 20);

        private FakeClock _clock;
        private List<JudgementRecord> _judged;

        private CombatResolver MakeResolver(double lockout)
        {
            _clock = new FakeClock(T - 2.0);
            var windows = new JudgementWindows(WINDOW, PARTIAL_EXTENSION, LATE_TOLERANCE, MASH_INTERVAL, MASH_SCALE);
            var r = new CombatResolver(_clock, windows, GRACE, lockout);
            _judged = new List<JudgementRecord>();
            r.Judged += x => _judged.Add(x);
            r.RegisterAttack(SABER, CombatSide.Left, T, LEAD);
            return r;
        }

        private JudgementRecord Parry(CombatResolver r, double t)
        {
            _clock.Now = t;
            return r.Submit(CombatResponse.Parry, CombatSide.Left, t);
        }

        [Test]
        public void EarlyPress_AtWindowOpenMinusEpsilon_IsWhiffAndStartsLockout()
        {
            CombatResolver r = MakeResolver(LOCKOUT);

            JudgementRecord press = Parry(r, EARLY_PRESS);

            Assert.AreEqual(CombatResult.Whiff, press.Result);
            Assert.AreEqual(EARLY_PRESS + LOCKOUT, r.LockedUntil(CombatResponse.Parry), 1e-9);
            Assert.AreEqual(1, r.PendingAttacks.Count);
        }

        [Test]
        public void RePress_AtExactLockoutEnd_IsJudged()
        {
            CombatResolver r = MakeResolver(LOCKOUT);
            Parry(r, EARLY_PRESS);

            JudgementRecord second = Parry(r, EARLY_PRESS + LOCKOUT); // Δ ≈ 0.131

            Assert.AreEqual(CombatResult.Perfect, second.Result);
            Assert.IsFalse(second.Mashed, "the first press after a lockout is exempt from anti-mash");
            Assert.AreEqual(0, r.PendingAttacks.Count);
        }

        // Early press at T - 0.32 (Tell 1 heard), lockout ends at T - 0.2: the re-press has Δ = 0.200,
        // inside the full Perfect window (0.220) but outside the halved one (0.110), and only
        // 0.12 s after the early press, so anti-mash would apply without the exemption.
        private const double REPRESS_DELTA = 0.200;
        private const double EARLY_PRESS_FAR = T - REPRESS_DELTA - LOCKOUT;
        private const double REPRESS_AFTER_LOCKOUT = EARLY_PRESS_FAR + LOCKOUT;

        [Test]
        public void FirstPressAfterLockout_ExemptFromMash_GetsFullPerfectWindow()
        {
            CombatResolver r = MakeResolver(LOCKOUT);
            Parry(r, EARLY_PRESS_FAR);

            JudgementRecord second = Parry(r, REPRESS_AFTER_LOCKOUT); // 0.12 s after the last Parry, Δ = 0.200

            Assert.IsFalse(second.Mashed);
            Assert.AreEqual(CombatResult.Perfect, second.Result);
        }

        [Test]
        public void PressAfterTheExemptPress_IsMashedAgain()
        {
            const double SECOND_ATTACK = T + 0.15;
            const double THIRD_PRESS = SECOND_ATTACK - 0.200; // 0.15 s after the exempt press, Δ = 0.200
            CombatResolver r = MakeResolver(LOCKOUT);
            r.RegisterAttack(SABER, CombatSide.Left, SECOND_ATTACK, LEAD);
            Parry(r, EARLY_PRESS_FAR);
            Parry(r, REPRESS_AFTER_LOCKOUT);

            JudgementRecord third = Parry(r, THIRD_PRESS);

            Assert.IsTrue(third.Mashed, "the exemption covers only the first press after the lockout");
            Assert.AreEqual(CombatResult.Partial, third.Result);
        }

        [Test]
        public void MashWithoutLockout_StillApplies_AtIntervalMinusEpsilon()
        {
            const double SECOND_ATTACK = T + MASH_INTERVAL - ONE_MS;
            CombatResolver r = MakeResolver(LOCKOUT);
            r.RegisterAttack(SABER, CombatSide.Left, SECOND_ATTACK, LEAD);
            Parry(r, T - 0.200);                       // on-time Perfect, no lockout

            JudgementRecord second = Parry(r, SECOND_ATTACK - 0.200); // 0.299 s later, Δ = 0.200

            Assert.IsTrue(second.Mashed);
            Assert.AreEqual(CombatResult.Partial, second.Result);
        }

        [Test]
        public void MashWithoutLockout_NotApplied_AtExactInterval()
        {
            const double SECOND_ATTACK = T + MASH_INTERVAL;
            CombatResolver r = MakeResolver(LOCKOUT);
            r.RegisterAttack(SABER, CombatSide.Left, SECOND_ATTACK, LEAD);
            Parry(r, T - 0.200);

            JudgementRecord second = Parry(r, SECOND_ATTACK - 0.200); // exactly 0.3 s later

            Assert.IsFalse(second.Mashed);
            Assert.AreEqual(CombatResult.Perfect, second.Result);
        }

        [Test]
        public void RePress_JustBeforeLockoutEnd_IsIgnored()
        {
            CombatResolver r = MakeResolver(LOCKOUT);
            Parry(r, EARLY_PRESS);
            int eventsBefore = _judged.Count;

            JudgementRecord second = Parry(r, EARLY_PRESS + LOCKOUT - ONE_MS);

            Assert.AreEqual(CombatResult.Ignored, second.Result);
            Assert.AreEqual(eventsBefore, _judged.Count, "an ignored press raises no event");
            Assert.AreEqual(EARLY_PRESS + LOCKOUT, r.LockedUntil(CombatResponse.Parry), 1e-9, "no extension");
            Assert.AreEqual(1, r.PendingAttacks.Count);
        }

        [Test]
        public void IgnoredPress_DoesNotBlockJudgingAtLockoutEnd()
        {
            CombatResolver r = MakeResolver(LOCKOUT);
            Parry(r, EARLY_PRESS);
            Parry(r, EARLY_PRESS + LOCKOUT - ONE_MS);

            JudgementRecord third = Parry(r, EARLY_PRESS + LOCKOUT);

            Assert.AreEqual(CombatResult.Perfect, third.Result);
        }

        [Test]
        public void LockoutPastWindowEnd_AttackLandsAsHitTooEarly()
        {
            CombatResolver r = MakeResolver(LONG_LOCKOUT);
            Parry(r, EARLY_PRESS);

            JudgementRecord inWindow = Parry(r, T); // would be Perfect, but still locked out
            _clock.Now = T + LATE_TOLERANCE + GRACE + ONE_MS;
            r.Tick();

            Assert.AreEqual(CombatResult.Ignored, inWindow.Result);
            JudgementRecord last = _judged[_judged.Count - 1];
            Assert.AreEqual(CombatResult.Hit, last.Result);
            Assert.AreEqual(HitReason.TooEarly, last.Reason);
        }

        [Test]
        public void LockoutOnlyAffectsThatResponse()
        {
            CombatResolver r = MakeResolver(LOCKOUT);
            Parry(r, EARLY_PRESS);

            _clock.Now = T;
            JudgementRecord dodge = r.Submit(CombatResponse.Dodge, CombatSide.Left, T - ONE_MS * 100);

            // DEV-28: the Dodge answers no Saber, but it is not Ignored either: the lockout is the Parry's alone.
            Assert.AreEqual(CombatResult.Whiff, dodge.Result);
            Assert.AreEqual(double.NegativeInfinity, r.LockedUntil(CombatResponse.Dodge));
        }

        [Test]
        public void PressBeforeTell1_IsWhiffWithoutLockout()
        {
            CombatResolver r = MakeResolver(LOCKOUT);

            Parry(r, T - LEAD - ONE_MS);

            Assert.AreEqual(double.NegativeInfinity, r.LockedUntil(CombatResponse.Parry));
        }

        [Test]
        public void PressWithNoAttack_StartsNoLockout()
        {
            _clock = new FakeClock(0.0);
            var r = new CombatResolver(_clock, JudgementWindows.GddDefault, GRACE, LOCKOUT);

            r.Submit(CombatResponse.Parry, CombatSide.Left, 1.0);

            Assert.AreEqual(double.NegativeInfinity, r.LockedUntil(CombatResponse.Parry));
        }

        [Test]
        public void ConfigDefault_IsPointOneTwoSeconds()
        {
            var config = ScriptableObject.CreateInstance<CombatJudgementConfig>();
            try
            {
                Assert.AreEqual((float)LOCKOUT, config.EarlyPressLockoutSeconds, 1e-6f);
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void LockoutDuration_ComesFromResolverSetting()
        {
            CombatResolver r = MakeResolver(LOCKOUT);
            r.EarlyPressLockoutSeconds = LONG_LOCKOUT;

            Parry(r, EARLY_PRESS);

            Assert.AreEqual(EARLY_PRESS + LONG_LOCKOUT, r.LockedUntil(CombatResponse.Parry), 1e-9);
        }
    }

    internal static class JudgementListExtensions
    {
        public static int CountWhere(this List<JudgementRecord> list, System.Func<JudgementRecord, bool> predicate)
        {
            int n = 0;
            foreach (JudgementRecord r in list) if (predicate(r)) n++;
            return n;
        }
    }
}
