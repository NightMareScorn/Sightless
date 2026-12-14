using System.Collections.Generic;
using NUnit.Framework;
using Sightless.Combat;
using Sightless.Enemies;
using UnityEngine;

namespace Sightless.Tests.Combat
{
    /// <summary>
    /// DEV-07 S3b/T7 (GDD 2.3, 5.6): an attack whose target is out of reach misses both ways: no Hit, no Perfect or
    /// Partial, so no Stagger and no Opening. A press is judged at once, its reach checked at the press (the Dodge with
    /// the position predicted at T); an unanswered attack is checked when it lands (T).
    /// </summary>
    public class AttackReachTests
    {
        private const double T = 10.0;
        private const int DAMAGE = 20;
        private const float PLAYER_HALF = 0.3f;
        private const float ENEMY_HALF = 0.4f;
        private const float SABER_REACH = 2f;
        private const float SPEAR_REACH = 3f;
        private const float DARTS_SPREAD = 1.5f;
        private const float DARTS_RANGE = 10f;
        private const float ROLL = 4f;

        private static readonly AttackSpec SABER = new AttackSpec("Saber", CombatResponse.Parry, DAMAGE);
        private static readonly AttackSpec SPEAR = new AttackSpec("Spear", CombatResponse.Dodge, DAMAGE, requiresFacing: false);
        private static readonly AttackSpec DARTS = new AttackSpec("Darts", CombatResponse.Strike, DAMAGE);

        private FakeClock _clock;
        private CombatResolver _resolver;
        private List<JudgementRecord> _judged;
        private List<JudgementRecord> _answered;
        private bool _inReach;

        [SetUp]
        public void SetUp()
        {
            _clock = new FakeClock(T - 1.0);
            _resolver = new CombatResolver(_clock, JudgementWindows.GddDefault);
            _judged = new List<JudgementRecord>();
            _answered = new List<JudgementRecord>();
            _resolver.Judged += r => _judged.Add(r);
            _resolver.Answered += r => _answered.Add(r);
            _inReach = true;
        }

        private IncomingAttack Register(AttackSpec spec, CombatSide side = CombatSide.Left) =>
            _resolver.RegisterAttack(spec, side, T, 1.0, null, () => _inReach);

        private void TickAt(double t)
        {
            _clock.Now = t;
            _resolver.Tick();
        }

        private JudgementRecord Press(CombatResponse response, CombatSide facing, double t)
        {
            _clock.Now = t;
            return _resolver.Submit(response, facing, t);
        }

        // ---------- resolver ----------

        [Test]
        public void OutOfReach_NoPress_IsMiss_NeverAHit()
        {
            Register(SABER);
            _inReach = false;

            TickAt(T);
            TickAt(T + 1.0);

            Assert.AreEqual(1, _judged.Count);
            Assert.AreEqual(CombatResult.Miss, _judged[0].Result);
            Assert.AreEqual(0, _resolver.PendingAttacks.Count);
        }

        [Test]
        public void OutOfReach_PerfectPressBeforeT_IsMissAtThePress_NoPerfectRaised()
        {
            // Arrange
            Register(SABER);
            _inReach = false;

            // Act
            JudgementRecord atPress = Press(CombatResponse.Parry, CombatSide.Left, T - 0.05);

            // Assert
            Assert.AreEqual(CombatResult.Miss, atPress.Result, "no Perfect, so no Stagger and no Opening");
            Assert.AreEqual(1, _judged.Count, "final at the press, nothing waits for T");
            Assert.AreEqual(CombatResult.Miss, _judged[0].Result);
            Assert.AreEqual(CombatResponse.Parry, _judged[0].Response);
            Assert.AreEqual(1, _answered.Count, "the press itself was seen");
        }

        [Test]
        public void InReach_ParryEarly_IsJudgedAtThePress_NotAtT()
        {
            // Arrange
            Register(SABER);

            // Act: 0.2 s early, the clang must play now (T7).
            JudgementRecord r = Press(CombatResponse.Parry, CombatSide.Left, T - 0.2);

            // Assert
            Assert.AreEqual(1, _judged.Count);
            Assert.IsTrue(r.Result == CombatResult.Perfect || r.Result == CombatResult.Partial, r.Result.ToString());
            Assert.AreEqual(T - 0.2, _judged[0].ResolvedAt, 1e-9, "resolved at the press");
        }

        [Test]
        public void InReach_PerfectPress_ReachIsAskedOnce_LaterMovesChangeNothing()
        {
            // Arrange
            Register(SABER);
            Press(CombatResponse.Parry, CombatSide.Left, T - 0.05);

            // Act
            _inReach = false; // moved away after the press
            TickAt(T);
            TickAt(T + 1.0);

            // Assert
            Assert.AreEqual(1, _judged.Count);
            Assert.AreEqual(CombatResult.Perfect, _judged[0].Result);
            Assert.AreEqual(T - 0.05, _judged[0].PressTime, 1e-9, "keeps the press time (Stagger starts there)");
        }

        [Test]
        public void InReach_NoPress_IsStillAnUnansweredHit()
        {
            Register(SABER);
            TickAt(T);
            Assert.AreEqual(0, _judged.Count, "in reach: waits for a late press");

            TickAt(T + 0.2);

            Assert.AreEqual(1, _judged.Count);
            Assert.AreEqual(CombatResult.Hit, _judged[0].Result);
            Assert.AreEqual(HitReason.Unanswered, _judged[0].Reason);
        }

        [Test]
        public void InReach_WrongPressBeforeT_IsHitAtThePress()
        {
            // Arrange
            Register(SABER);

            // Act: a Parry facing away from the Saber
            Press(CombatResponse.Parry, CombatSide.Right, T - 0.05);

            // Assert
            Assert.AreEqual(1, _judged.Count);
            Assert.AreEqual(CombatResult.Hit, _judged[0].Result);
            Assert.AreEqual(HitReason.WrongSide, _judged[0].Reason);
        }

        [Test]
        public void PressDeliveredInTheFrameOfT_ChecksTheReachAtOnce()
        {
            Register(SABER);
            _inReach = false;
            _clock.Now = T + 0.01; // the frame after T, Tick not run yet
            JudgementRecord r = _resolver.Submit(CombatResponse.Parry, CombatSide.Left, T - 0.005);

            Assert.AreEqual(CombatResult.Miss, r.Result);
            Assert.AreEqual(1, _judged.Count);
            Assert.AreEqual(CombatResult.Miss, _judged[0].Result);
        }

        [Test]
        public void PressReachTest_IsUsedInsteadOfTheAttacksOwn()
        {
            // Arrange: in reach now, but the press says where the player will be (the Dodge).
            Register(SPEAR, CombatSide.Right);
            int asked = 0;

            // Act
            _clock.Now = T - 0.2;
            JudgementRecord r = _resolver.Submit(CombatResponse.Dodge, CombatSide.Right, T - 0.2,
                a => { asked++; return false; });

            // Assert
            Assert.AreEqual(1, asked);
            Assert.AreEqual(CombatResult.Miss, r.Result);
        }

        [Test]
        public void NoReachTest_ResolvesAtThePressAsBefore()
        {
            _resolver.RegisterAttack(SABER, CombatSide.Left, T);
            Press(CombatResponse.Parry, CombatSide.Left, T - 0.05);
            Assert.AreEqual(1, _judged.Count);
            Assert.AreEqual(CombatResult.Perfect, _judged[0].Result);
        }

        [Test]
        public void Miss_EndsTheAttackForTheEnemy()
        {
            Assert.IsTrue(LiveAttackTracker<int>.EndsAttack(CombatResult.Miss));
        }

        // ---------- geometry (GDD 5.6) ----------

        [Test]
        public void Saber_PlayerBehindIt_IsOutOfReach()
        {
            // Saber at 0 facing right (it planned the attack with the player on its right); the player is now behind.
            Assert.IsFalse(AttackReach.InFront(0f, 1, -1f, SABER_REACH, ENEMY_HALF, PLAYER_HALF));
            Assert.IsTrue(AttackReach.InFront(0f, 1, 1.8f, SABER_REACH, ENEMY_HALF, PLAYER_HALF));
        }

        [TestCase(2.7f, true)]  // 2 + 0.4 + 0.3
        [TestCase(2.8f, false)]
        public void Saber_ReachIs2UnitsPlusBothHalfBodies(float dx, bool expected)
        {
            Assert.AreEqual(expected, AttackReach.InFront(0f, 1, dx, SABER_REACH, ENEMY_HALF, PLAYER_HALF));
        }

        [Test]
        public void Spear_RollAway4UnitsFrom1Point5_IsOutOfReach()
        {
            const float start = 1.5f;
            Assert.IsTrue(AttackReach.InFront(0f, 1, start, SPEAR_REACH, ENEMY_HALF, PLAYER_HALF));
            Assert.IsFalse(AttackReach.InFront(0f, 1, start + ROLL, SPEAR_REACH, ENEMY_HALF, PLAYER_HALF), "5.5 u > 3.7 u");
        }

        [Test]
        public void Darts_Roll4UnitsFromTheAimPoint_Misses_StandingStillIsJudged()
        {
            const float aim = -2f;
            Assert.IsTrue(AttackReach.NearAimPoint(aim, aim, DARTS_SPREAD, PLAYER_HALF), "standing still");
            Assert.IsTrue(AttackReach.NearAimPoint(aim, aim + 1.8f, DARTS_SPREAD, PLAYER_HALF), "edge: 1.5 + 0.3");
            Assert.IsFalse(AttackReach.NearAimPoint(aim, aim + ROLL, DARTS_SPREAD, PLAYER_HALF), "rolled away");
        }

        [Test]
        public void Darts_AimIsTakenAtTell1_NotAtTell2()
        {
            // Arrange: Darts Tell 1 is 1.0 s before T, Tell 2 only 0.112 s (too late for a 0.3 s roll to escape).
            const double lead = 1.0;

            // Act
            double aimTime = AttackReach.AimTime(T, lead);

            // Assert
            Assert.AreEqual(T - lead, aimTime, 1e-9);
        }

        [Test]
        public void Darts_Roll4UnitsAfterTell1_IsMissAtT()
        {
            // Arrange: the player stands at -2 at Tell 1 (aim), then rolls 4 u away before T.
            const float aim = -2f;
            Register(DARTS);
            _inReach = AttackReach.NearAimPoint(aim, aim + ROLL, DARTS_SPREAD, PLAYER_HALF);

            // Act
            TickAt(T);

            // Assert
            Assert.AreEqual(1, _judged.Count);
            Assert.AreEqual(CombatResult.Miss, _judged[0].Result);
        }

        [Test]
        public void Darts_StandingStillAfterTell1_IsAnUnansweredHit()
        {
            // Arrange
            const float aim = -2f;
            Register(DARTS);
            _inReach = AttackReach.NearAimPoint(aim, aim, DARTS_SPREAD, PLAYER_HALF);

            // Act
            TickAt(T + 0.5);

            // Assert
            Assert.AreEqual(CombatResult.Hit, _judged[0].Result);
        }

        [TestCase(6f, true)]
        [TestCase(10f, true)]
        [TestCase(10.05f, false)]
        [TestCase(14f, false)]
        public void Darts_ThrowsOnlyWithin10Units(float distance, bool throws)
        {
            // Arrange: thrower at -8 (sandbox), player to its right.
            const float thrower = -8f;

            // Act
            bool result = AttackReach.CanStart(AttackReachShape.AroundAimPoint, DARTS_SPREAD, DARTS_RANGE,
                new Vector2(thrower, 0.9f), new Vector2(thrower + distance, 0.9f), ENEMY_HALF, PLAYER_HALF);

            // Assert
            Assert.AreEqual(throws, result);
        }

        [Test]
        public void Darts_NoMaxRange_AlwaysThrows()
        {
            Assert.IsTrue(AttackReach.CanStart(AttackReachShape.AroundAimPoint, DARTS_SPREAD, 0f, Vector2.zero,
                new Vector2(100f, 0f), ENEMY_HALF, PLAYER_HALF));
        }

        // ---------- may the attack start (DEV-25 D, E) ----------

        [TestCase(2.7f, true)]   // 2 + 0.4 + 0.3
        [TestCase(-2.7f, true)]  // either side: it turns to the player when it plans
        [TestCase(2.8f, false)]
        [TestCase(8f, false)]
        public void Saber_StartsOnlyWithThePlayerInItsReach(float dx, bool starts)
        {
            bool result = AttackReach.CanStart(AttackReachShape.Front, SABER_REACH, 0f, new Vector2(0f, 0.9f),
                new Vector2(dx, 0.8f), ENEMY_HALF, PLAYER_HALF);

            Assert.AreEqual(starts, result);
        }

        [TestCase(3.7f, true)]   // 3 + 0.4 + 0.3
        [TestCase(3.8f, false)]
        public void Spear_StartsOnlyWithThePlayerInItsReach(float dx, bool starts)
        {
            bool result = AttackReach.CanStart(AttackReachShape.Front, SPEAR_REACH, 0f, new Vector2(0f, 0.9f),
                new Vector2(dx, 0.8f), ENEMY_HALF, PLAYER_HALF);

            Assert.AreEqual(starts, result);
        }

        [Test]
        public void Front_MaxRangeIsIgnored_TheReachDecides()
        {
            Assert.IsFalse(AttackReach.CanStart(AttackReachShape.Front, SABER_REACH, 10f, Vector2.zero, new Vector2(5f, 0f),
                ENEMY_HALF, PLAYER_HALF));
        }

        [TestCase(7f, 6f, true)]    // straight line 9.2 u: a Dart on a ledge throws down onto the floor below
        [TestCase(9f, 6f, false)]   // 10.8 u, though |dx| is only 9
        [TestCase(0f, 10f, true)]   // straight below, 10 u
        [TestCase(0f, 10.1f, false)]
        public void Darts_MeasureTheStraightLineDistance_VerticalIncluded(float dx, float dy, bool throws)
        {
            var thrower = new Vector2(0f, 6.9f);

            bool result = AttackReach.CanStart(AttackReachShape.AroundAimPoint, DARTS_SPREAD, DARTS_RANGE, thrower,
                thrower + new Vector2(dx, -dy), ENEMY_HALF, PLAYER_HALF);

            Assert.AreEqual(throws, result);
        }

        [Test]
        public void Darts_StandingStill_StrikeOnTimeIsPerfect()
        {
            Register(DARTS);
            Press(CombatResponse.Strike, CombatSide.Left, T);
            TickAt(T);
            Assert.AreEqual(CombatResult.Perfect, _judged[0].Result);
        }

        [Test]
        public void Spear_PerfectDodgeRollingAway_IsMissAtThePress()
        {
            // Arrange: Spearman at 0 facing left, player at -1.5; the roll goes 4 u left in 0.3 s, T is 0.2 s away.
            Register(SPEAR, CombatSide.Right);
            float atT = PlayerMovementModelPredict(-1.5f, -1, 0.2f);

            // Act
            _clock.Now = T - 0.2;
            JudgementRecord r = _resolver.Submit(CombatResponse.Dodge, CombatSide.Left, T - 0.2,
                a => AttackReach.InFront(0f, -1, atT, SPEAR_REACH, ENEMY_HALF, PLAYER_HALF));

            // Assert
            Assert.AreEqual(CombatResult.Miss, r.Result);
            Assert.AreEqual(1, _judged.Count, "at the press, not at T");
        }

        [Test]
        public void Spear_PerfectDodgeRollingThrough_IsPerfectAtThePress()
        {
            // Arrange: the roll is pulled through the Spearman: in reach wherever it ends (S3b point 3).
            Register(SPEAR, CombatSide.Right);

            // Act
            _clock.Now = T;
            JudgementRecord r = _resolver.Submit(CombatResponse.Dodge, CombatSide.Right, T, a => true);

            // Assert
            Assert.AreEqual(CombatResult.Perfect, r.Result);
            Assert.AreEqual(1, _judged.Count);
        }

        [Test]
        public void Darts_StrikeAfterRollingAwayFromTheAimPoint_IsMiss()
        {
            // Arrange: aimed at -2 at Tell 1; the player rolled 4 u away, then Strikes on time.
            const float aim = -2f;
            Register(DARTS);
            _inReach = AttackReach.NearAimPoint(aim, aim + ROLL, DARTS_SPREAD, PLAYER_HALF);

            // Act
            JudgementRecord r = Press(CombatResponse.Strike, CombatSide.Left, T);

            // Assert
            Assert.AreEqual(CombatResult.Miss, r.Result);
        }

        [TestCase(0f, 0f)]
        [TestCase(0.15f, 2f)]
        [TestCase(0.3f, 4f)]
        [TestCase(1f, 4f)]
        public void PredictDodgeX_Roll_Covers4UnitsIn0Point3Seconds(float seconds, float expected)
        {
            Assert.AreEqual(expected, Sightless.Player.PlayerMovementModel.PredictDodgeX(0f, 1, 4f, 0.3f, seconds), 1e-4f);
        }

        [Test]
        public void PredictDodgeX_AirDashLeft_Covers3Point5UnitsIn0Point15Seconds()
        {
            Assert.AreEqual(-3.5f, Sightless.Player.PlayerMovementModel.PredictDodgeX(0f, -1, 3.5f, 0.15f, 0.2f), 1e-4f);
        }

        private static float PlayerMovementModelPredict(float startX, int dir, float seconds) =>
            Sightless.Player.PlayerMovementModel.PredictDodgeX(startX, dir, ROLL, 0.3f, seconds);
        // ---- U2: the numbers behind a Dodge's reach, for the readout ----

        [Test]
        public void DodgeLine_RollStillInReach_ShowsTheGapAndPerfect()
        {
            // Arrange: Spearman at 0 facing right; the roll is predicted 2.1 u from its body at T.
            float playerX = ENEMY_HALF + PLAYER_HALF + 2.1f;

            // Act
            ReachReport r = AttackReach.Report(AttackReachShape.Front, SPEAR_REACH, 0f, 1, ENEMY_HALF, 0f, playerX, PLAYER_HALF);

            // Assert
            Assert.IsTrue(r.InReach);
            Assert.AreEqual("Dodge vs Spearman: predicted 2.1 u at T (reach 3.0) → PERFECT",
                AttackReach.DodgeLine("Spearman", r, CombatResult.Perfect));
        }

        [Test]
        public void DodgeLine_RollOutOfReach_ShowsTheGapAndMiss()
        {
            float playerX = ENEMY_HALF + PLAYER_HALF + 3.4f;

            ReachReport r = AttackReach.Report(AttackReachShape.Front, SPEAR_REACH, 0f, 1, ENEMY_HALF, 0f, playerX, PLAYER_HALF);

            Assert.IsFalse(r.InReach);
            Assert.AreEqual("Dodge vs Spearman: predicted 3.4 u at T (reach 3.0) → MISS",
                AttackReach.DodgeLine("Spearman", r, CombatResult.Miss));
        }

        [Test]
        public void DodgeLine_BehindTheEnemy_SaysSo()
        {
            ReachReport r = AttackReach.Report(AttackReachShape.Front, SPEAR_REACH, 0f, 1, ENEMY_HALF, 0f, -1.7f, PLAYER_HALF);

            Assert.IsTrue(r.Behind);
            Assert.IsFalse(r.InReach);
            Assert.AreEqual("Dodge vs Spearman: predicted behind it, 1.0 u at T (reach 3.0) → MISS",
                AttackReach.DodgeLine("Spearman", r, CombatResult.Miss));
        }

        [TestCase(0, 10.0)]
        [TestCase(1, 10.0 + 1.0 - 0.6)]
        [TestCase(2, 10.0 + 1.0 - 0.6)]
        public void AimTime_FirstThrowAtTell1_LaterThrowsWhenTheThrowBeforeLands(int hitIndex, double expected)
        {
            // DEV-28 Q3: Tell 1 at 10.0, lead 1.0 s; throws 0.6 s apart. Throw i lands at 11.0 + 0.6 i.
            double t = 11.0 + 0.6 * hitIndex;
            double lead = 1.0 + 0.6 * hitIndex;

            double aim = AttackReach.AimTime(t, lead, hitIndex, 0.6);

            Assert.AreEqual(hitIndex == 0 ? expected : t - 0.6, aim, 1e-9);
        }

        [Test]
        public void Report_Thrown_DistanceFromTheAimPoint()
        {
            ReachReport r = AttackReach.Report(AttackReachShape.AroundAimPoint, DARTS_SPREAD, -8f, 1, ENEMY_HALF, 0f, 2.0f,
                PLAYER_HALF);

            Assert.AreEqual(1.7f, r.Distance, 1e-4f);
            Assert.IsFalse(r.InReach);
        }

        [Test]
        public void Report_InReach_AlwaysAgreesWithIsInReach()
        {
            foreach (AttackReachShape shape in new[] { AttackReachShape.Front, AttackReachShape.AroundAimPoint })
                foreach (int facing in new[] { -1, 1 })
                    for (float x = -6f; x <= 6f; x += 0.05f)
                    {
                        bool expected = AttackReach.IsInReach(shape, SPEAR_REACH, 0f, facing, ENEMY_HALF, 0.5f, x, PLAYER_HALF);
                        ReachReport r = AttackReach.Report(shape, SPEAR_REACH, 0f, facing, ENEMY_HALF, 0.5f, x, PLAYER_HALF);
                        Assert.AreEqual(expected, r.InReach, $"{shape} facing {facing} x {x}");
                        if (!r.Behind) Assert.AreEqual(expected, r.Distance <= SPEAR_REACH + 1e-3f, $"{shape} facing {facing} x {x}");
                    }
        }
        // ---- U4: F2 (force Partial) is not used up by a Miss ----

        [Test]
        public void ForcedPartial_PressOutOfReach_IsMiss_AndF2StaysArmed()
        {
            // Arrange
            Register(SABER);
            _inReach = false;
            _resolver.ForceNextPartial = true;

            // Act
            JudgementRecord r = Press(CombatResponse.Parry, CombatSide.Left, T);

            // Assert
            Assert.AreEqual(CombatResult.Miss, r.Result);
            Assert.IsTrue(_resolver.ForceNextPartial);
        }

        [Test]
        public void ForcedPartial_AfterAMiss_TheNextAnswerInReach_IsPartial()
        {
            // Arrange: the first attack missed with F2 armed.
            Register(SABER);
            _inReach = false;
            _resolver.ForceNextPartial = true;
            Press(CombatResponse.Parry, CombatSide.Left, T);
            _resolver.RegisterAttack(SABER, CombatSide.Left, T + 2.0, 1.0, null, () => true);

            // Act: an on-time Parry in reach.
            JudgementRecord r = Press(CombatResponse.Parry, CombatSide.Left, T + 2.0);

            // Assert
            Assert.AreEqual(CombatResult.Partial, r.Result);
            Assert.IsFalse(_resolver.ForceNextPartial, "used up by the Partial");
        }

        [Test]
        public void ForcedPartial_InReach_IsUsedUp()
        {
            Register(SABER);
            _resolver.ForceNextPartial = true;

            JudgementRecord r = Press(CombatResponse.Parry, CombatSide.Left, T);

            Assert.AreEqual(CombatResult.Partial, r.Result);
            Assert.IsFalse(_resolver.ForceNextPartial);
        }
    }
}
