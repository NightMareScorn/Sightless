using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Sightless.Combat;
using Sightless.Prologue;
using Sightless.Tests.Combat;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.Prologue
{
    /// <summary>
    /// LD-01 fix 1 A and Q-F2: the Saber and the Spearman run into arena A from the right. <see cref="PrologueEntrance"/>
    /// slides at a steady speed, chases the Disciple and stops at reach − 0.5 (Saber 1.5, Spearman 2.5), the Spearman never
    /// right of x 73. In the beat model: the run in comes before the Tell 1 once; the enemy stays held while running; a
    /// Disciple right of x 70.5 (Saber: 75) first walks to x 68 with the controls locked; the Spearman always has at least
    /// 5 u behind it to the right wall, wherever the Disciple stands in arena A.
    /// </summary>
    public class PrologueEntranceTests
    {
        private const string SABER_ATTACK = "Assets/_Project/Data/Attacks/Attack_Saber.asset";
        private const string SPEAR_ATTACK = "Assets/_Project/Data/Attacks/Attack_Spear.asset";
        private const float DT = 1f / 60f;
        private const float BEHIND_MIN = 5f;      // Perfect Dodge pull ≤ 4 u + room
        private const float PLAYER_HALF_WIDTH = 0.3f;

        private FakeClock _clock;
        private PrologueSettings _s;
        private PrologueLayout _l;
        private PrologueBeatModel _m;
        private readonly List<PrologueCommand> _cmds = new List<PrologueCommand>();

        [SetUp]
        public void SetUp()
        {
            _clock = new FakeClock(500.0);
            _s = PrologueSettings.Default;
            _l = PrologueLayout.Default;
            _m = new PrologueBeatModel(_clock, _s, _l);
        }

        private List<PrologueCommand> Take()
        {
            _cmds.Clear();
            _m.Drain(_cmds);
            return new List<PrologueCommand>(_cmds);
        }

        private static float Reach(string path)
        {
            var a = AssetDatabase.LoadAssetAtPath<AttackDefinition>(path);
            Assert.IsNotNull(a, path);
            return a.ReachUnits;
        }

        private PrologueEntrance Spearman(float from) =>
            new PrologueEntrance(PrologueEnemy.Spearman, from, Reach(SPEAR_ATTACK) - _s.entryStopMargin, _s.entrySpeed,
                Mathf.Min(from, _l.spearmanMaxStopX));

        private static float Run(PrologueEntrance e, float playerX)
        {
            for (int i = 0; i < 60 * 20 && !e.Step(playerX, DT); i++) { }
            Assert.IsTrue(e.Arrived, "arrived");
            return e.X;
        }

        /// <summary>Beat 4 is due with the Disciple at <paramref name="x"/>: the Saber is dead and P3-03 has ended.</summary>
        private List<PrologueCommand> SpearmanDueAt(float x)
        {
            _m.JumpTo(3);
            _m.OnEntranceArrived(PrologueEnemy.Saber);
            _m.OnFeet(new Vector2(x, 1f), true);
            _m.OnEnemyDied(PrologueEnemy.Saber);
            Take();
            _m.OnSequenceFinished(PrologueBeatModel.KEY_SABER_DEAD);
            return Take();
        }

        // ---------- the slide ----------

        [Test]
        public void Saber_StopsOneAndAHalfFromTheDisciple_AtSixUnitsPerSecond()
        {
            var e = new PrologueEntrance(PrologueEnemy.Saber, _l.saberEntryX, Reach(SABER_ATTACK) - _s.entryStopMargin,
                _s.entrySpeed, _l.saberEntryX);

            e.Step(61f, 1f);
            Assert.AreEqual(_l.saberEntryX - 6f, e.X, 1e-4f, "6 u in 1 s");
            Assert.IsFalse(e.Arrived);
            float x = Run(e, 61f);

            Assert.AreEqual(62.5f, x, 1e-4f);
        }

        [Test]
        public void Spearman_StopsTwoAndAHalfAway()
        {
            Assert.AreEqual(63.5f, Run(Spearman(_l.spearmanEntryX), 61f), 1e-4f);
        }

        [Test]
        public void Entrance_ChasesADiscipleThatMoves()
        {
            PrologueEntrance e = Spearman(_l.spearmanEntryX);
            float player = 61f;
            for (int i = 0; i < 60 && !e.Step(player, DT); i++) player += 2f * DT; // walks right at 2 u/s

            float x = Run(e, player);

            Assert.AreEqual(player + 2.5f, x, 1e-4f);
        }

        [Test]
        public void Spearman_NeverStopsRightOfSeventyThree()
        {
            PrologueEntrance e = Spearman(_l.spearmanEntryX);
            e.Step(65f, 0.2f);

            float x = Run(e, 77f); // the Disciple ran back toward the right wall meanwhile

            Assert.AreEqual(73f, x, 1e-4f);
            Assert.GreaterOrEqual(_l.arenaA.y - x, BEHIND_MIN);
        }

        // ---------- in the beat model ----------

        [Test]
        public void Beat2_RunInBeforeTheTellOnce_HeldWhileRunning()
        {
            _m.JumpTo(2);
            List<PrologueCommand> c = Take();

            int show = c.FindIndex(k => k.Kind == PrologueCommandKind.EnemyShow && k.Enemy == PrologueEnemy.Saber && k.Flag);
            int held = c.FindLastIndex(k => k.Kind == PrologueCommandKind.EnemyHeld && k.Enemy == PrologueEnemy.Saber);
            int enter = c.FindIndex(k => k.Kind == PrologueCommandKind.EnemyEnter && k.Enemy == PrologueEnemy.Saber);
            Assert.GreaterOrEqual(show, 0);
            Assert.IsTrue(c[held].Flag, "held while running: no turns, no combos, cannot be hit");
            Assert.Greater(enter, held);
            Assert.AreEqual(_l.saberEntryX, c[enter].Value, 1e-4f);
            Assert.IsFalse(c.Any(k => k.Kind == PrologueCommandKind.PreviewTell1));
            Assert.IsTrue(_m.IsEntering);
            _clock.Now += 5.0;
            _m.Tick();
            Assert.IsFalse(Take().Any(k => k.Kind == PrologueCommandKind.PlaySequence), "no TEACH before the arrival");

            _m.OnEntranceArrived(PrologueEnemy.Saber);
            c = Take();

            Assert.IsTrue(c.Any(k => k.Kind == PrologueCommandKind.EnemyHeld && k.Enemy == PrologueEnemy.Saber && !k.Flag));
            Assert.IsTrue(c.Any(k => k.Kind == PrologueCommandKind.PreviewTell1 && k.Enemy == PrologueEnemy.Saber));
            Assert.IsTrue(_m.HoldsCombos, "combos held until the TEACH ends");
            Assert.IsFalse(_m.IsEntering);
        }

        [Test]
        public void Beat4_AfterP303_SpearmanRunsIn_WallsStayOn_ThenTellOnceAndTeach()
        {
            List<PrologueCommand> c = SpearmanDueAt(65f);

            Assert.AreEqual(4, _m.Beat);
            Assert.AreEqual(PrologueArena.A, _m.LockedArena);
            Assert.IsFalse(c.Any(k => k.Kind == PrologueCommandKind.Walls));
            Assert.IsTrue(c.Any(k => k.Kind == PrologueCommandKind.EnemyEnter && k.Enemy == PrologueEnemy.Spearman
                                     && Mathf.Approximately(k.Value, _l.spearmanEntryX)));
            Assert.IsFalse(c.Any(k => k.Kind == PrologueCommandKind.DiscipleMove), "x 65 leaves room");

            _m.OnEntranceArrived(PrologueEnemy.Spearman);
            c = Take();
            Assert.IsTrue(c.Any(k => k.Kind == PrologueCommandKind.PreviewTell1 && k.Enemy == PrologueEnemy.Spearman));
            _clock.Now += _s.previewAheadSeconds + _s.previewToTeachSeconds + 0.01;
            _m.Tick();
            Assert.IsTrue(Take().Any(k => k.Kind == PrologueCommandKind.PlaySequence && k.Key == PrologueBeatModel.KEY_TEACH_SPEAR));
        }

        [TestCase(70.6f)]
        [TestCase(74f)]
        [TestCase(77.7f)]
        public void Beat4_DiscipleRightOf70Point5_WalksToSixtyEightWithControlsLocked_ThenTheSpearman(float x)
        {
            List<PrologueCommand> c = SpearmanDueAt(x);

            int locked = c.FindIndex(k => k.Kind == PrologueCommandKind.LockControls && k.Flag);
            int walk = c.FindIndex(k => k.Kind == PrologueCommandKind.DiscipleMove);
            Assert.GreaterOrEqual(locked, 0, "controls locked");
            Assert.Greater(walk, locked);
            Assert.AreEqual(_l.arenaACentreX, c[walk].Value, 1e-4f);
            Assert.IsTrue(c[walk].Flag, "faces right on arrival");
            Assert.AreEqual(_s.discipleWalkSpeed, c[walk].Value2, 1e-4f);
            Assert.IsFalse(c.Any(k => k.Kind == PrologueCommandKind.EnemyEnter), "the Spearman waits");

            _m.OnDiscipleArrived();
            c = Take();

            int unlocked = c.FindIndex(k => k.Kind == PrologueCommandKind.LockControls && !k.Flag);
            int enter = c.FindIndex(k => k.Kind == PrologueCommandKind.EnemyEnter && k.Enemy == PrologueEnemy.Spearman);
            Assert.GreaterOrEqual(unlocked, 0, "controls back");
            Assert.Greater(enter, unlocked);
        }

        [TestCase(60f)]
        [TestCase(70.5f)]
        public void Beat4_DiscipleAtOrLeftOf70Point5_NoWalk(float x)
        {
            List<PrologueCommand> c = SpearmanDueAt(x);

            Assert.IsFalse(c.Any(k => k.Kind == PrologueCommandKind.DiscipleMove));
            Assert.IsFalse(c.Any(k => k.Kind == PrologueCommandKind.LockControls));
            Assert.IsTrue(c.Any(k => k.Kind == PrologueCommandKind.EnemyEnter));
        }

        [Test]
        public void Spearman_AtLeastFiveUnitsBehind_ForEveryDiscipleXInArenaA()
        {
            float minX = _l.arenaA.x + PLAYER_HALF_WIDTH, maxX = _l.arenaA.y - PLAYER_HALF_WIDTH;
            for (float x = minX; x <= maxX + 1e-4f; x += 0.1f)
            {
                // The model's walk rule, then the slide.
                float standAt = x > _l.spearmanRoomX ? _l.arenaACentreX : x;
                float stop = Run(Spearman(_l.spearmanEntryX), standAt);

                Assert.GreaterOrEqual(_l.arenaA.y - stop, BEHIND_MIN - 1e-4f, $"Disciple at {x:0.0}");
                Assert.GreaterOrEqual(stop - standAt, 2.5f - 1e-4f, $"Disciple at {x:0.0}: not closer than 2.5");
            }
        }

        [Test]
        public void Saber_DiscipleRightOf75_WalksFirst_LeftOf75_RunsInAtOnce()
        {
            _m.JumpTo(1);
            Take();
            _m.OnFeet(new Vector2(58f, 1f), true); // beat 2, not locked yet
            _m.OnFeet(new Vector2(76f, 1f), true); // locks at 60 with the feet already at 76 (a fast run in)
            List<PrologueCommand> c = Take();
            Assert.IsTrue(c.Any(k => k.Kind == PrologueCommandKind.DiscipleMove));
            Assert.IsFalse(c.Any(k => k.Kind == PrologueCommandKind.EnemyEnter));

            _m.JumpTo(2); // x 61
            c = Take();
            Assert.IsFalse(c.Any(k => k.Kind == PrologueCommandKind.DiscipleMove));
            Assert.IsTrue(c.Any(k => k.Kind == PrologueCommandKind.EnemyEnter && k.Enemy == PrologueEnemy.Saber));
        }

        [Test]
        public void DeathInBeat3_SaberRunsInAgain_FullHealth_NoTeach()
        {
            _m.JumpTo(3);
            _m.OnEntranceArrived(PrologueEnemy.Saber);
            Take();

            _m.OnPlayerDied();
            _m.OnRespawned();
            List<PrologueCommand> c = Take();

            Assert.IsTrue(c.Any(k => k.Kind == PrologueCommandKind.EnemyReset && k.Enemy == PrologueEnemy.Saber && k.Flag));
            Assert.IsTrue(c.Any(k => k.Kind == PrologueCommandKind.EnemyEnter && k.Enemy == PrologueEnemy.Saber));
            _m.OnEntranceArrived(PrologueEnemy.Saber);
            c = Take();
            Assert.IsTrue(c.Any(k => k.Kind == PrologueCommandKind.EnemyHeld && k.Enemy == PrologueEnemy.Saber && !k.Flag));
            Assert.IsFalse(c.Any(k => k.Kind == PrologueCommandKind.PreviewTell1 || k.Kind == PrologueCommandKind.PlaySequence));
        }

        [Test]
        public void JumpToFour_SaberGone_SpearmanRunsIn_WallsOn()
        {
            _m.Start();
            Take();

            _m.JumpTo(4);
            List<PrologueCommand> c = Take();

            Assert.AreEqual(4, _m.Beat);
            Assert.AreEqual(PrologueArena.A, _m.LockedArena);
            Assert.IsTrue(c.Any(k => k.Kind == PrologueCommandKind.Walls && k.Arena == PrologueArena.A && k.Flag));
            Assert.IsTrue(c.Any(k => k.Kind == PrologueCommandKind.EnemyShow && k.Enemy == PrologueEnemy.Saber && !k.Flag));
            Assert.IsTrue(c.Any(k => k.Kind == PrologueCommandKind.EnemyEnter && k.Enemy == PrologueEnemy.Spearman));
            Assert.IsFalse(c.Any(k => k.Kind == PrologueCommandKind.DiscipleMove), "x 61");
        }
    }
}
