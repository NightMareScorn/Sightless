using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Sightless.CameraRig;
using Sightless.Dialogue;
using Sightless.Prologue;
using Sightless.Tests.Combat;
using UnityEngine;

namespace Sightless.Tests.Prologue
{
    /// <summary>
    /// LD-01 spec E, F, I, K: the eight beats with fake events, in order; beat 2 → 3 at the first Stagger; the Tell 1 preview
    /// and the combo hold around each TEACH; beat 6's right bandit held until the left one dies; beat 7's beam (the scene itself: PrologueHallSceneTests; health 30
    /// after exactly 1.0 s, Tea 2, no way on without a drink after it); lines said once; death and respawn per beat; the
    /// debug jumps; beat 8's order to the end.
    /// </summary>
    public class PrologueBeatModelTests
    {
        private const double T0 = 1000.0;
        private const double EPS = 1e-6;

        private FakeClock _clock;
        private PrologueBeatModel _m;
        private PrologueSettings _s;
        private PrologueLayout _l;
        private readonly List<PrologueCommand> _cmds = new List<PrologueCommand>();

        [SetUp]
        public void SetUp()
        {
            _clock = new FakeClock(T0);
            _s = PrologueSettings.Default;
            _l = PrologueLayout.Default;
            _m = new PrologueBeatModel(_clock, _s, _l);
            _cmds.Clear();
        }

        // ---------- helpers ----------

        private List<PrologueCommand> Take()
        {
            _cmds.Clear();
            _m.Drain(_cmds);
            return new List<PrologueCommand>(_cmds);
        }

        private void Feet(float x, float y = 1f, bool grounded = true) => _m.OnFeet(new Vector2(x, y), grounded);

        private void Wait(double seconds)
        {
            const double step = 1.0 / 60.0;
            double end = _clock.Now + seconds;
            while (_clock.Now < end - 1e-9)
            {
                _clock.Now = System.Math.Min(end, _clock.Now + step);
                _m.Tick();
            }
        }

        private static bool Has(IEnumerable<PrologueCommand> cmds, PrologueCommandKind kind) => cmds.Any(c => c.Kind == kind);

        private static bool HasCall(IEnumerable<PrologueCommand> cmds, string id) =>
            cmds.Any(c => c.Kind == PrologueCommandKind.PlayCall && c.Key == id);

        private static PrologueCommand? Seq(IEnumerable<PrologueCommand> cmds, string key)
        {
            foreach (PrologueCommand c in cmds)
                if (c.Kind == PrologueCommandKind.PlaySequence && c.Key == key) return c;
            return null;
        }

        private static bool HasWalls(IEnumerable<PrologueCommand> cmds, PrologueArena a, bool on) =>
            cmds.Any(c => c.Kind == PrologueCommandKind.Walls && c.Arena == a && c.Flag == on);

        private static bool HasEnemy(IEnumerable<PrologueCommand> cmds, PrologueCommandKind kind, PrologueEnemy e, bool flag) =>
            cmds.Any(c => c.Kind == kind && c.Enemy == e && c.Flag == flag);

        /// <summary>Through the TEACH of a teach arena (preview, TEACH, pause): returns everything emitted.</summary>
        private List<PrologueCommand> RunTeach(string key)
        {
            var all = new List<PrologueCommand>();
            // Arena A: the Saber / the Spearman first runs in (the director reports the arrival).
            if (key == PrologueBeatModel.KEY_TEACH_SABER) _m.OnEntranceArrived(PrologueEnemy.Saber);
            if (key == PrologueBeatModel.KEY_TEACH_SPEAR) _m.OnEntranceArrived(PrologueEnemy.Spearman);
            Wait(_s.previewAheadSeconds + _s.previewToTeachSeconds);
            all.AddRange(Take());
            Assert.IsNotNull(Seq(all, key), $"TEACH {key} started");
            _m.OnSequenceFinished(key);
            Wait(_s.teachToFightSeconds);
            all.AddRange(Take());
            return all;
        }

        // ---------- 1. the whole Prologue in order ----------

        [Test]
        public void WholePrologue_OneToEight_InOrder()
        {
            _m.Start();
            List<PrologueCommand> c = Take();
            Assert.IsTrue(c.Any(x => x.Kind == PrologueCommandKind.Sound && x.Sound == PrologueSound.Bell));
            CollectionAssert.AreEqual(new[] { "P1-01", "P1-02" }, Seq(c, PrologueBeatModel.KEY_YARD).Value.Lines);
            Assert.AreEqual(1, _m.Beat);

            Feet(29.5f, 6f);
            Assert.IsTrue(HasCall(Take(), "P1-03"));
            Feet(58f);
            Assert.AreEqual(2, _m.Beat);
            Assert.IsFalse(_m.Engaged, "not locked before 60");

            Feet(60f);
            c = Take();
            Assert.IsTrue(HasWalls(c, PrologueArena.A, true));
            Assert.IsTrue(c.Any(x => x.Kind == PrologueCommandKind.CameraHold && x.Arena == PrologueArena.A));
            Assert.IsTrue(c.Any(x => x.Kind == PrologueCommandKind.EnemyEnter && x.Enemy == PrologueEnemy.Saber));
            Assert.IsFalse(Has(c, PrologueCommandKind.PreviewTell1), "the Tell 1 once waits for the run in");
            _m.OnEntranceArrived(PrologueEnemy.Saber);
            Assert.IsTrue(Take().Any(x => x.Kind == PrologueCommandKind.PreviewTell1 && x.Enemy == PrologueEnemy.Saber));
            RunTeach(PrologueBeatModel.KEY_TEACH_SABER);
            _m.OnStaggered(PrologueEnemy.Saber);
            Assert.AreEqual(3, _m.Beat);
            _m.OnEnemyDied(PrologueEnemy.Saber);
            Assert.IsNotNull(Seq(Take(), PrologueBeatModel.KEY_SABER_DEAD));
            Assert.AreEqual(3, _m.Beat, "waits for P3-03");
            _m.OnSequenceFinished(PrologueBeatModel.KEY_SABER_DEAD);
            c = Take();
            Assert.IsFalse(HasWalls(c, PrologueArena.A, false), "arena A stays locked for the Spearman");
            Assert.IsFalse(Has(c, PrologueCommandKind.CameraRelease));
            Assert.IsTrue(HasEnemy(c, PrologueCommandKind.EnemyShow, PrologueEnemy.Spearman, true));
            Assert.AreEqual(4, _m.Beat);
            Assert.AreEqual(PrologueArena.A, _m.LockedArena);

            RunTeach(PrologueBeatModel.KEY_TEACH_SPEAR);
            _m.OnEnemyDied(PrologueEnemy.Spearman);
            c = Take();
            Assert.IsTrue(HasWalls(c, PrologueArena.A, false));
            Assert.IsTrue(Has(c, PrologueCommandKind.CameraRelease));
            Assert.AreEqual(5, _m.Beat);

            Feet(88f);
            Assert.IsTrue(HasWalls(Take(), PrologueArena.C, true));
            RunTeach(PrologueBeatModel.KEY_TEACH_DARTS);
            _m.OnEnemyDied(PrologueEnemy.DartThrower);
            Assert.IsTrue(HasWalls(Take(), PrologueArena.C, false));
            Assert.AreEqual(6, _m.Beat);

            Feet(118f);
            Assert.IsTrue(HasWalls(Take(), PrologueArena.D, true));
            Feet(124f);
            Assert.IsNotNull(Seq(Take(), PrologueBeatModel.KEY_TWO_BANDITS));
            _m.OnSequenceFinished(PrologueBeatModel.KEY_TWO_BANDITS);
            _m.OnEnemyDied(PrologueEnemy.BanditLeft);
            _m.OnEnemyDied(PrologueEnemy.BanditRight);
            c = Take();
            Assert.IsTrue(HasWalls(c, PrologueArena.D, false));
            Assert.AreEqual(7, _m.Beat);

            Feet(138f);
            Assert.IsTrue(HasWalls(Take(), PrologueArena.Hall, true));
            BeamFalls();
            Take();
            _m.OnDrank();
            Assert.IsNotNull(Seq(Take(), PrologueBeatModel.KEY_BETTER));
            _m.OnSequenceFinished(PrologueBeatModel.KEY_BETTER);
            Assert.IsTrue(HasWalls(Take(), PrologueArena.Hall, false));
            Assert.AreEqual(8, _m.Beat);

            Feet(162f);
            Assert.IsNotNull(Seq(Take(), PrologueBeatModel.KEY_FLUTE));
            RunBeat8ToTheEnd();
            Assert.IsTrue(_m.IsFinished);
        }

        // ---------- 2. beat 2 → 3 at the first Stagger ----------

        [Test]
        public void Beat2_FirstStagger_MovesToBeat3AtOnce_WithP301()
        {
            _m.JumpTo(2);
            RunTeach(PrologueBeatModel.KEY_TEACH_SABER);

            _m.OnStaggered(PrologueEnemy.Saber);

            Assert.AreEqual(3, _m.Beat);
            Assert.IsTrue(HasCall(Take(), "P3-01"));
        }

        [Test]
        public void Beat3_EveryStagger_P301()
        {
            _m.JumpTo(3);
            Take();
            _m.OnStaggered(PrologueEnemy.Saber);
            _m.OnStaggerEnded(PrologueEnemy.Saber);
            Take();

            _m.OnStaggered(PrologueEnemy.Saber);

            Assert.IsTrue(HasCall(Take(), "P3-01"));
        }

        [Test]
        public void Beat2_SaberKilledWithoutAStagger_StillEndsAfterP303()
        {
            _m.JumpTo(2);
            RunTeach(PrologueBeatModel.KEY_TEACH_SABER);

            _m.OnEnemyDied(PrologueEnemy.Saber);
            _m.OnSequenceFinished(PrologueBeatModel.KEY_SABER_DEAD);

            Assert.AreEqual(4, _m.Beat);
        }

        // ---------- 3. preview and combo hold around TEACH ----------

        [TestCase(2, PrologueEnemy.Saber, PrologueBeatModel.KEY_TEACH_SABER, HintAction.Parry)]
        [TestCase(4, PrologueEnemy.Spearman, PrologueBeatModel.KEY_TEACH_SPEAR, HintAction.Parry)] // DEV-28
        [TestCase(5, PrologueEnemy.DartThrower, PrologueBeatModel.KEY_TEACH_DARTS, HintAction.Parry)]
        public void TeachArena_PreviewAndHoldBeforeTeach_ReleaseAfter(int beat, PrologueEnemy enemy, string key, HintAction hint)
        {
            _m.JumpTo(beat);
            List<PrologueCommand> c = Take();
            if (beat <= 4) // arena A: the enemy runs in first (fix 1), the rest starts on its arrival
            {
                _m.OnEntranceArrived(enemy);
                c.AddRange(Take());
            }

            Assert.IsTrue(c.Any(x => x.Kind == PrologueCommandKind.ComboHold && x.Flag), "held");
            Assert.IsTrue(HasEnemy(c, PrologueCommandKind.EnemyHeld, enemy, false), "joins");
            Assert.IsTrue(c.Any(x => x.Kind == PrologueCommandKind.PreviewTell1 && x.Enemy == enemy));
            Assert.IsTrue(c.Any(x => x.Kind == PrologueCommandKind.ArmHits && x.Hint == hint));
            Assert.IsNull(Seq(c, key), "TEACH comes after the preview");
            Assert.IsTrue(_m.HoldsCombos);

            Wait(_s.previewAheadSeconds + _s.previewToTeachSeconds - 0.05);
            Assert.IsNull(Seq(Take(), key));
            Wait(0.05);
            Assert.IsNotNull(Seq(Take(), key));
            Wait(5.0);
            Assert.IsTrue(_m.HoldsCombos, "held until the TEACH ends");

            _m.OnSequenceFinished(key);
            Wait(_s.teachToFightSeconds - 0.05);
            Assert.IsFalse(Take().Any(x => x.Kind == PrologueCommandKind.ComboHold));
            Wait(0.05);
            Assert.IsTrue(Take().Any(x => x.Kind == PrologueCommandKind.ComboHold && !x.Flag), "released");
            Assert.IsFalse(_m.HoldsCombos);
        }

        [Test]
        public void Beat6_NoPreview_CombosHeldDuringP601()
        {
            _m.JumpTo(6);
            List<PrologueCommand> c = Take();

            Assert.IsFalse(Has(c, PrologueCommandKind.PreviewTell1));
            Assert.IsTrue(_m.HoldsCombos);
            Assert.IsNotNull(Seq(c, PrologueBeatModel.KEY_TWO_BANDITS));
            _m.OnSequenceFinished(PrologueBeatModel.KEY_TWO_BANDITS);
            Wait(_s.teachToFightSeconds);
            Assert.IsFalse(_m.HoldsCombos);
        }

        // ---------- 4. beat 6 ----------

        [Test]
        public void Beat6_RightBanditHeldUntilTheLeftDies_ElderPushedBack()
        {
            _m.JumpTo(5);
            RunTeach(PrologueBeatModel.KEY_TEACH_DARTS);
            _m.OnEnemyDied(PrologueEnemy.DartThrower);
            Feet(118f);
            List<PrologueCommand> c = Take();
            Assert.IsFalse(HasEnemy(c, PrologueCommandKind.EnemyShow, PrologueEnemy.BanditLeft, true), "not before 124");

            Feet(124f);
            c = Take();
            Assert.IsTrue(HasEnemy(c, PrologueCommandKind.EnemyShow, PrologueEnemy.BanditLeft, true));
            Assert.IsTrue(HasEnemy(c, PrologueCommandKind.EnemyHeld, PrologueEnemy.BanditLeft, false));
            Assert.IsTrue(HasEnemy(c, PrologueCommandKind.EnemyShow, PrologueEnemy.BanditRight, true));
            Assert.IsTrue(HasEnemy(c, PrologueCommandKind.EnemyHeld, PrologueEnemy.BanditRight, true), "right held");
            Assert.IsTrue(c.Any(x => x.Kind == PrologueCommandKind.ElderHold && Mathf.Approximately(x.Value, 129f)));
            Assert.IsTrue(c.Any(x => x.Kind == PrologueCommandKind.Callouts && !x.Flag), "no \"Saber!\" in beat 6");
            _m.OnSequenceFinished(PrologueBeatModel.KEY_TWO_BANDITS);
            Wait(1.0);
            _m.OnTell1(PrologueEnemy.BanditLeft);
            c = Take();
            Assert.IsTrue(HasCall(c, "P6-02"));
            Assert.IsFalse(HasEnemy(c, PrologueCommandKind.EnemyHeld, PrologueEnemy.BanditRight, false), "still held");

            _m.OnEnemyDied(PrologueEnemy.BanditLeft);
            c = Take();
            Assert.IsNotNull(Seq(c, PrologueBeatModel.KEY_GOT_PAST));
            Assert.IsTrue(c.Any(x => x.Kind == PrologueCommandKind.ElderPushBack && Mathf.Approximately(x.Value, 1.5f)));
            Assert.IsTrue(HasEnemy(c, PrologueCommandKind.EnemyHeld, PrologueEnemy.BanditRight, false), "joins now");

            _m.OnTell1(PrologueEnemy.BanditRight);
            Assert.IsTrue(HasCall(Take(), "P6-04"));
            _m.OnTell1(PrologueEnemy.BanditRight);
            Assert.IsTrue(HasCall(Take(), "P6-04"), "every Tell 1");
            _m.OnEnemyDied(PrologueEnemy.BanditRight);
            c = Take();
            Assert.IsTrue(HasWalls(c, PrologueArena.D, false));
            Assert.IsTrue(c.Any(x => x.Kind == PrologueCommandKind.Callouts && x.Flag), "CALLs back");
            Assert.AreEqual(7, _m.Beat);
        }

        // ---------- 5. beat 7 ----------

        [Test]
        public void Beat7_TeaBackToTwoAtTheStart()
        {
            _m.JumpTo(7);

            Assert.IsTrue(Take().Any(x => x.Kind == PrologueCommandKind.RefillTea && Mathf.Approximately(x.Value, 2f)));
        }

        /// <summary>Beat 7's scene up to the Disciple standing again (P7-01 typed, the Elder at its spot, t0 + 1.8).</summary>
        private void BeamFalls()
        {
            _m.OnLineTyped("P7-01");
            _m.OnElderLeadArrived();
            Wait(_s.crackAfterTypedSeconds + EPS);
            Wait(_s.beamHitSeconds + _s.kneelSeconds + EPS);
        }

        [Test]
        public void Beat7_NoDrink_NoWayOn()
        {
            _m.JumpTo(7);
            BeamFalls();
            Wait(60.0);
            _m.OnSequenceFinished(PrologueBeatModel.KEY_ROOF);
            Feet(153f);

            Assert.AreEqual(7, _m.Beat);
            Assert.AreEqual(PrologueArena.Hall, _m.LockedArena);
            Assert.IsFalse(HasWalls(Take(), PrologueArena.Hall, false));
        }

        [Test]
        public void Beat7_DrinkBeforeTheBeam_DoesNotCount()
        {
            _m.JumpTo(7);
            _m.OnDrank();
            Assert.IsNull(Seq(Take(), PrologueBeatModel.KEY_BETTER));
            BeamFalls();

            Assert.AreEqual(7, _m.Beat);
            _m.OnDrank();
            PrologueCommand? better = Seq(Take(), PrologueBeatModel.KEY_BETTER);
            Assert.IsNotNull(better, "a drink after the beam");
            Assert.IsTrue(better.Value.Interrupt, "P7-04 may replace P7-02");
            _m.OnSequenceFinished(PrologueBeatModel.KEY_BETTER);
            Assert.AreEqual(8, _m.Beat);
        }

        // ---------- 6. lines said once ----------

        [Test]
        public void Beat2_FirstHitAndFirstEarlyPress_SaidOnce()
        {
            _m.JumpTo(2);
            RunTeach(PrologueBeatModel.KEY_TEACH_SABER);

            _m.OnPlayerHit();
            _m.OnEarlyWhiff();
            List<PrologueCommand> c = Take();
            Assert.IsTrue(HasCall(c, "P2-04"));
            Assert.IsTrue(HasCall(c, "P2-05"));
            _m.OnPlayerHit();
            _m.OnEarlyWhiff();
            c = Take();
            Assert.IsFalse(HasCall(c, "P2-04"));
            Assert.IsFalse(HasCall(c, "P2-05"));
        }

        [Test]
        public void Beat3_StaggerEndsWithoutACounter_P302Once()
        {
            _m.JumpTo(3);
            _m.OnStaggered(PrologueEnemy.Saber);
            Take();

            _m.OnStaggerEnded(PrologueEnemy.Saber);
            Assert.IsTrue(HasCall(Take(), "P3-02"));
            _m.OnStaggered(PrologueEnemy.Saber);
            _m.OnStaggerEnded(PrologueEnemy.Saber);
            Assert.IsFalse(HasCall(Take(), "P3-02"), "once");
        }

        [Test]
        public void Beat3_CounterDuringTheStagger_NoP302()
        {
            _m.JumpTo(3);
            _m.OnStaggered(PrologueEnemy.Saber);
            _m.OnCounter(PrologueEnemy.Saber);

            _m.OnStaggerEnded(PrologueEnemy.Saber);

            Assert.IsFalse(HasCall(Take(), "P3-02"));
            Assert.IsFalse(_m.HasSaid("P3-02"));
        }

        [Test]
        public void P404_NotForAnotherEnemysStagger_NorOutsideBeat4()
        {
            // Arrange
            _m.JumpTo(4);
            Take();

            // Act
            _m.OnStaggered(PrologueEnemy.BanditLeft);

            // Assert
            Assert.IsFalse(HasCall(Take(), "P4-04"));
            _m.JumpTo(6);
            Take();
            _m.OnStaggered(PrologueEnemy.Spearman);
            Assert.IsFalse(HasCall(Take(), "P4-04"));
        }

        [Test]
        public void SpearmanStaggerAndReflectedDarts_SaidOnce()
        {
            // DEV-28: P4-04 "He reels! Strike!" when a Perfect on the last thrust staggers the Spearman.
            _m.JumpTo(4);
            _m.OnStaggered(PrologueEnemy.Spearman);
            _m.OnStaggered(PrologueEnemy.Spearman);
            Assert.AreEqual(1, Take().Count(x => x.Kind == PrologueCommandKind.PlayCall && x.Key == "P4-04"));

            _m.JumpTo(5);
            _m.OnDartsReflected();
            _m.OnDartsReflected();
            Assert.AreEqual(1, Take().Count(x => x.Kind == PrologueCommandKind.PlayCall && x.Key == "P5-04"));
        }

        [Test]
        public void P703_FirstTimeAtFortyPercentInBeats2To6_BeforeAnyDrink_Once()
        {
            _m.JumpTo(4);
            Take();
            _m.OnHealthChanged(41, 100);
            Assert.IsNull(Seq(Take(), PrologueBeatModel.KEY_DEEP_WOUNDS));
            _m.OnHealthChanged(40, 100);
            Assert.IsNotNull(Seq(Take(), PrologueBeatModel.KEY_DEEP_WOUNDS));
            _m.OnHealthChanged(20, 100);
            Assert.IsNull(Seq(Take(), PrologueBeatModel.KEY_DEEP_WOUNDS), "once");
        }

        [Test]
        public void P703_NotAfterADrink_NotInBeat7()
        {
            _m.JumpTo(4);
            _m.OnDrank();
            _m.OnHealthChanged(20, 100);
            Assert.IsNull(Seq(Take(), PrologueBeatModel.KEY_DEEP_WOUNDS));

            var fresh = new PrologueBeatModel(_clock, _s, _l);
            fresh.JumpTo(7);
            fresh.OnHealthChanged(30, 100);
            var c = new List<PrologueCommand>();
            fresh.Drain(c);
            Assert.IsNull(Seq(c, PrologueBeatModel.KEY_DEEP_WOUNDS));
        }

        [Test]
        public void LinesSaidOnce_NotSaidAgainAfterARespawn()
        {
            _m.JumpTo(2);
            RunTeach(PrologueBeatModel.KEY_TEACH_SABER);
            _m.OnPlayerHit();
            _m.OnEarlyWhiff();
            Take();

            _m.OnPlayerDied();
            _m.OnRespawned();
            Take();
            _m.OnPlayerHit();
            _m.OnEarlyWhiff();

            List<PrologueCommand> c = Take();
            Assert.IsFalse(HasCall(c, "P2-04"));
            Assert.IsFalse(HasCall(c, "P2-05"));
        }

        // ---------- 7. death and respawn ----------

        [TestCase(2, PrologueEnemy.Saber, 61f)]
        [TestCase(3, PrologueEnemy.Saber, 61f)]
        [TestCase(4, PrologueEnemy.Spearman, 61f)]
        [TestCase(5, PrologueEnemy.DartThrower, 89f)]
        public void DeathInBeatN_BackAtItsPoint_ItsEnemyReset_P001_NoTeach(int beat, PrologueEnemy enemy, float x)
        {
            _m.JumpTo(beat);
            if (beat <= 4) _m.OnEntranceArrived(enemy);
            Wait(10.0);
            if (beat != 3)
            {
                _m.OnSequenceFinished(beat == 2 ? PrologueBeatModel.KEY_TEACH_SABER
                    : beat == 4 ? PrologueBeatModel.KEY_TEACH_SPEAR : PrologueBeatModel.KEY_TEACH_DARTS);
                Wait(1.0);
            }
            Take();

            _m.OnPlayerDied();
            Assert.AreEqual(new Vector2(x, 1f), _m.RespawnPoint);
            _m.OnRespawned();
            Wait(10.0);
            List<PrologueCommand> c = Take();

            Assert.AreEqual(beat, _m.Beat);
            bool runsIn = beat <= 4;
            Assert.IsTrue(HasEnemy(c, PrologueCommandKind.EnemyReset, enemy, runsIn), "its enemy back, full health");
            Assert.AreEqual(1, c.Count(k => k.Kind == PrologueCommandKind.EnemyReset), "earlier enemies stay dead");
            Assert.IsTrue(HasCall(c, "P0-01"));
            if (runsIn)
            {
                Assert.IsTrue(c.Any(k => k.Kind == PrologueCommandKind.EnemyEnter && k.Enemy == enemy), "runs in again");
                Assert.IsFalse(Has(c, PrologueCommandKind.DiscipleMove), "x 61 leaves room");
                _m.OnEntranceArrived(enemy);
                Wait(10.0);
                c.AddRange(Take());
                Assert.IsTrue(HasEnemy(c, PrologueCommandKind.EnemyHeld, enemy, false), "released on arrival");
            }
            Assert.IsFalse(Has(c, PrologueCommandKind.PreviewTell1), "no preview again");
            Assert.IsFalse(Has(c, PrologueCommandKind.PlaySequence), "no TEACH again");
            Assert.IsFalse(Has(c, PrologueCommandKind.Walls), "the arena stays locked");
        }

        [Test]
        public void DeathInBeat6_BothBanditsBack_RightHeldAgain_ElderAtTheBlock()
        {
            _m.JumpTo(6);
            _m.OnSequenceFinished(PrologueBeatModel.KEY_TWO_BANDITS);
            _m.OnEnemyDied(PrologueEnemy.BanditLeft);
            Take();

            _m.OnPlayerDied();
            Assert.AreEqual(new Vector2(125f, 1f), _m.RespawnPoint);
            _m.OnRespawned();
            List<PrologueCommand> c = Take();

            Assert.IsTrue(HasEnemy(c, PrologueCommandKind.EnemyReset, PrologueEnemy.BanditLeft, false));
            Assert.IsTrue(HasEnemy(c, PrologueCommandKind.EnemyReset, PrologueEnemy.BanditRight, true), "held again");
            Assert.IsTrue(c.Any(x => x.Kind == PrologueCommandKind.ElderPlace && Mathf.Approximately(x.Value, 129f)));
            Assert.IsTrue(HasCall(c, "P0-01"));
            Assert.IsNull(Seq(c, PrologueBeatModel.KEY_TWO_BANDITS), "no P6-01 again");

            _m.OnEnemyDied(PrologueEnemy.BanditLeft);
            Assert.IsTrue(HasEnemy(Take(), PrologueCommandKind.EnemyHeld, PrologueEnemy.BanditRight, false),
                "the left one dies again: the right one joins");
        }

        [Test]
        public void Dying_NothingHappensUntilTheRespawn()
        {
            _m.JumpTo(2);
            RunTeach(PrologueBeatModel.KEY_TEACH_SABER);
            _m.OnPlayerDied();

            _m.OnPlayerHit();
            _m.OnStaggered(PrologueEnemy.Saber);
            Feet(172f);

            Assert.AreEqual(2, _m.Beat);
            Assert.IsFalse(HasCall(Take(), "P2-04"));
        }

        [Test]
        public void RespawnPlan_EnemiesAndPointsPerBeat()
        {
            Assert.AreEqual(0, PrologueRespawn.Plan(1, _l, _s).Resets.Count);
            Assert.AreEqual(0, PrologueRespawn.Plan(7, _l, _s).Resets.Count);
            PrologueRespawnPlan six = PrologueRespawn.Plan(6, _l, _s);
            Assert.AreEqual(2, six.Resets.Count);
            Assert.AreEqual(129f, six.ElderX);
            Assert.AreEqual(2, six.TeaCharges);
            Assert.IsTrue(six.ElderHolds);
            Assert.AreEqual(new Vector2(61f, 1f), PrologueRespawn.Plan(3, _l, _s).Point);
            Assert.IsFalse(PrologueRespawn.Plan(1, _l, _s).ElderHolds);
        }

        // ---------- 8. debug jumps ----------

        [TestCase(1, 2f)]
        [TestCase(2, 61f)]
        [TestCase(3, 61f)]
        [TestCase(4, 61f)]
        [TestCase(5, 89f)]
        [TestCase(6, 125f)]
        [TestCase(7, 139f)]
        [TestCase(8, 162f)]
        public void JumpTo_SetsTheBeat_EarlierEnemiesGone_PlayerAndElderPlaced(int beat, float x)
        {
            _m.Start();
            Take();

            _m.JumpTo(beat);
            List<PrologueCommand> c = Take();

            Assert.AreEqual(beat, _m.Beat);
            Assert.IsTrue(Has(c, PrologueCommandKind.ResetForJump));
            Assert.IsTrue(c.Any(k => k.Kind == PrologueCommandKind.MovePlayer && Mathf.Approximately(k.Value, x)));
            Assert.IsTrue(c.Any(k => k.Kind == PrologueCommandKind.ElderPlace
                                     && Mathf.Approximately(k.Value, _l.ElderRespawnX(beat))));
            foreach (PrologueEnemy e in PrologueEnums.AllEnemies)
            {
                bool gone = PrologueEnums.LastBeatOf(e) < beat;
                Assert.AreEqual(gone, HasEnemy(c, PrologueCommandKind.EnemyShow, e, false) && !HasEnemy(c,
                    PrologueCommandKind.EnemyReset, e, true), $"{e} gone in beat {beat}");
            }
            PrologueArena? arena = PrologueEnums.ArenaOf(beat);
            Assert.AreEqual(arena, _m.LockedArena, "walls");
            if (arena.HasValue) Assert.IsTrue(HasWalls(c, arena.Value, true));
        }

        [Test]
        public void JumpTo3_SaberRunsInThenFights_NoTeach()
        {
            _m.JumpTo(3);
            List<PrologueCommand> c = Take();
            Assert.IsTrue(c.Any(x => x.Kind == PrologueCommandKind.EnemyEnter && x.Enemy == PrologueEnemy.Saber));
            _m.OnEntranceArrived(PrologueEnemy.Saber);
            c.AddRange(Take());

            Assert.IsTrue(HasEnemy(c, PrologueCommandKind.EnemyHeld, PrologueEnemy.Saber, false));
            Assert.IsFalse(Has(c, PrologueCommandKind.PreviewTell1));
            Assert.IsFalse(_m.HoldsCombos);
        }

        [Test]
        public void JumpTo_KeepsLinesSaidOnce()
        {
            _m.JumpTo(4);
            _m.OnStaggered(PrologueEnemy.Spearman);
            _m.JumpTo(4);
            Take();

            _m.OnStaggered(PrologueEnemy.Spearman);

            Assert.IsFalse(HasCall(Take(), "P4-04"));
        }

        // ---------- 9. beat 8 ----------

        [Test]
        public void Beat8_LocksControls_ScenesInOrder_ThenEnds()
        {
            _m.JumpTo(8);
            List<PrologueCommand> c = Take();
            Assert.IsTrue(c.Any(x => x.Kind == PrologueCommandKind.LockControls && x.Flag));
            Assert.IsTrue(c.Any(x => x.Kind == PrologueCommandKind.Sound && x.Sound == PrologueSound.Flute));
            Assert.IsTrue(Has(c, PrologueCommandKind.SectLeader));
            CollectionAssert.AreEqual(new[] { "P8-01", "P8-02" }, Seq(c, PrologueBeatModel.KEY_FLUTE).Value.Lines);

            RunBeat8ToTheEnd();

            Assert.IsTrue(_m.IsFinished);
            Assert.IsFalse(Take().Any(x => x.Kind == PrologueCommandKind.LockControls && !x.Flag), "locked to the end");
        }

        private void RunBeat8ToTheEnd()
        {
            _m.OnSequenceFinished(PrologueBeatModel.KEY_FLUTE);
            Wait(_s.slashDelaySeconds);
            List<PrologueCommand> c = Take();
            Assert.IsTrue(Has(c, PrologueCommandKind.Slash));
            Assert.IsTrue(Has(c, PrologueCommandKind.ElderFall));
            Assert.IsNull(Seq(c, PrologueBeatModel.KEY_LIVE), "P8-03 after the Elder falls");
            Wait(_s.elderFallToLineSeconds);
            Assert.IsNotNull(Seq(Take(), PrologueBeatModel.KEY_LIVE));
            _m.OnSequenceFinished(PrologueBeatModel.KEY_LIVE);
            c = Take();
            Assert.IsTrue(Has(c, PrologueCommandKind.DiscipleFall));
            Assert.IsTrue(Has(c, PrologueCommandKind.FadeToBlack));
            Wait(_s.fadeSeconds + _s.blackToTextSeconds);
            PrologueCommand? black = Seq(Take(), PrologueBeatModel.KEY_BLACK);
            Assert.IsNotNull(black);
            CollectionAssert.AreEqual(new[] { "P8-04", "P8-05" }, black.Value.Lines);
            Assert.IsFalse(Has(Take(), PrologueCommandKind.End));
            _m.OnSequenceFinished(PrologueBeatModel.KEY_BLACK);
            Assert.IsTrue(Has(Take(), PrologueCommandKind.End));
        }

        // ---------- debug readout ----------

        [Test]
        public void Waiting_SaysWhatTheBeatWaitsFor()
        {
            _m.Start();
            StringAssert.Contains("58", _m.Waiting);
            _m.JumpTo(7);
            StringAssert.Contains("P7-01", _m.Waiting);
            BeamFalls();
            StringAssert.Contains("Tea", _m.Waiting);
        }
    }
}
