using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Sightless.Dialogue;
using Sightless.Prologue;
using Sightless.Tests.Combat;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.Prologue
{
    /// <summary>
    /// LD-01 fix 1 B: pushing into a locked arena's wall while an enemy in it lives, the Elder calls P0-02 "You have to
    /// defeat it first.", at most every 6 s; not with a box line up, not in the hall, not once the arena is open. The push
    /// is the body's side within 0.1 u of the wall with the move input toward it at |0.5| or more.
    /// </summary>
    public class PrologueWallNagTests
    {
        private FakeClock _clock;
        private PrologueSettings _s;
        private PrologueBeatModel _m;
        private readonly List<PrologueCommand> _cmds = new List<PrologueCommand>();

        [SetUp]
        public void SetUp()
        {
            _clock = new FakeClock(800.0);
            _s = PrologueSettings.Default;
            _m = new PrologueBeatModel(_clock, _s, PrologueLayout.Default);
        }

        private List<PrologueCommand> Take()
        {
            _cmds.Clear();
            _m.Drain(_cmds);
            return new List<PrologueCommand>(_cmds);
        }

        private int Nags(List<PrologueCommand> c) =>
            c.Count(k => k.Kind == PrologueCommandKind.PlayCall && k.Key == PrologueBeatModel.CALL_WALL);

        private void Wait(double s)
        {
            _clock.Now += s;
            _m.Tick();
        }

        [Test]
        public void ArenaALocked_SaberAlive_PushCallsP002_ThenNotAgainForSixSeconds()
        {
            _m.JumpTo(3);
            _m.OnEntranceArrived(PrologueEnemy.Saber);
            Take();

            _m.OnPushingWall(PrologueArena.A, false);
            Assert.AreEqual(1, Nags(Take()));

            Wait(_s.wallNagIntervalSeconds - 0.05);
            _m.OnPushingWall(PrologueArena.A, false);
            Assert.AreEqual(0, Nags(Take()), "not before 6 s");

            Wait(0.05);
            _m.OnPushingWall(PrologueArena.A, false);
            Assert.AreEqual(1, Nags(Take()));
        }

        [Test]
        public void BoxLineUp_NoCall()
        {
            _m.JumpTo(3);
            Take();

            _m.OnPushingWall(PrologueArena.A, true);

            Assert.AreEqual(0, Nags(Take()));
        }

        [Test]
        public void ArenaD_BothWallsCount_Hall_Never()
        {
            _m.JumpTo(6);
            Take();
            Assert.AreEqual(PrologueArena.D, _m.LockedArena);
            _m.OnPushingWall(PrologueArena.D, false);
            Assert.AreEqual(1, Nags(Take()));

            _m.JumpTo(7);
            Take();
            Wait(30.0);
            Take();
            _m.OnPushingWall(PrologueArena.Hall, false);
            Assert.AreEqual(0, Nags(Take()));
        }

        [Test]
        public void ArenaOpen_OrNotTheLockedArena_NoCall()
        {
            _m.JumpTo(5);
            Take();
            _m.OnPushingWall(PrologueArena.A, false);
            Assert.AreEqual(0, Nags(Take()), "arena A is behind");

            _m.OnEnemyDied(PrologueEnemy.DartThrower);
            Take();
            _m.OnPushingWall(PrologueArena.C, false);
            Assert.AreEqual(0, Nags(Take()), "open: the walls are off");
        }

        [Test]
        public void SaberDead_WaitingForTheSpearman_NoCall()
        {
            _m.JumpTo(3);
            _m.OnEntranceArrived(PrologueEnemy.Saber);
            _m.OnEnemyDied(PrologueEnemy.Saber);
            Take();

            _m.OnPushingWall(PrologueArena.A, false);

            Assert.AreEqual(0, Nags(Take()));
        }

        [TestCase(58.35f, -1f, true)]   // left side 58.05, wall 58
        [TestCase(58.45f, -1f, false)]  // 0.15 away
        [TestCase(58.35f, -0.4f, false)] // a light tilt is not a push
        [TestCase(58.35f, 1f, false)]   // away from it
        [TestCase(77.65f, 0.5f, true)]  // right wall 78
        [TestCase(77.55f, 1f, false)]
        public void PushesWall_TouchWithinATenthAndHoldTowardIt(float x, float move, bool expected)
        {
            Assert.AreEqual(expected, PrologueDirector.PushesWall(x, 0.3f, move, PrologueLayout.Default.arenaA));
        }

        [Test]
        public void DialogueDatabase_HasP002_AnElderCall()
        {
            var db = AssetDatabase.LoadAssetAtPath<DialogueDatabase>("Assets/_Project/Data/Dialogue/DialogueDatabase.asset");
            Assert.IsNotNull(db);

            DialogueLine line = db.Get(PrologueBeatModel.CALL_WALL);

            Assert.IsNotNull(line);
            Assert.AreEqual("You have to defeat it first.", line.Text);
            Assert.AreEqual(DialogueMode.Call, line.Mode);
        }
    }
}
