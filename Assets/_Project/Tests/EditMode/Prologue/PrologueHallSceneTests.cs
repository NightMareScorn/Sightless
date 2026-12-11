using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Sightless.CameraRig;
using Sightless.Prologue;
using Sightless.Tests.Combat;
using UnityEngine;

namespace Sightless.Tests.Prologue
{
    /// <summary>
    /// LD-01 fix 1 D, beat 7 remade: at x 138 the hall locks with the controls, Tea 2, the Elder leads to 147, the Disciple
    /// walks to 144, P7-01. t0 = the later of "P7-01 typed out + 0.4 s" and "the Elder at 147 + 0.2 s" (Q-F10): the crack,
    /// P7-01 cut; t0 + 0.3 dust and the push (144 → 147 in 0.4 s), t0 + 0.7 the Elder pushed 2.5 u right, t0 + 0.8 the beam
    /// starts falling, t0 + 1.0 the hit: health 30, Tea 2, sounds, shake, kneel, [P7-05, P7-02]; t0 + 1.8 the controls
    /// come back. A drink then: P7-04, then the hall opens.
    /// </summary>
    public class PrologueHallSceneTests
    {
        private const double STEP = 1.0 / 240.0;
        private const double EPS = 1e-6;

        private FakeClock _clock;
        private PrologueSettings _s;
        private PrologueLayout _l;
        private PrologueBeatModel _m;
        private readonly List<PrologueCommand> _cmds = new List<PrologueCommand>();
        private readonly List<(double at, PrologueCommand c)> _log = new List<(double, PrologueCommand)>();

        [SetUp]
        public void SetUp()
        {
            _clock = new FakeClock(900.0);
            _s = PrologueSettings.Default;
            _l = PrologueLayout.Default;
            _m = new PrologueBeatModel(_clock, _s, _l);
            _log.Clear();
        }

        private List<PrologueCommand> Take()
        {
            _cmds.Clear();
            _m.Drain(_cmds);
            foreach (PrologueCommand c in _cmds) _log.Add((_clock.Now, c));
            return new List<PrologueCommand>(_cmds);
        }

        private void Run(double seconds)
        {
            double end = _clock.Now + seconds;
            while (_clock.Now < end - 1e-9)
            {
                _clock.Now = System.Math.Min(end, _clock.Now + STEP);
                _m.Tick();
                Take();
            }
        }

        private double At(System.Func<PrologueCommand, bool> match)
        {
            foreach ((double at, PrologueCommand c) in _log)
                if (match(c)) return at;
            Assert.Fail("never sent");
            return double.NaN;
        }

        private bool Sent(System.Func<PrologueCommand, bool> match) => _log.Any(e => match(e.c));

        /// <summary>Into the hall (Shift + 7 / JumpTo(7) puts the feet at 139, past the lock at 138).</summary>
        private List<PrologueCommand> EnterHall()
        {
            _m.JumpTo(7);
            return Take();
        }

        [Test]
        public void HallIn_LocksControlsAndWalls_TeaTwo_ElderLeads_DiscipleWalks_P701()
        {
            List<PrologueCommand> c = EnterHall();

            Assert.AreEqual(PrologueArena.Hall, _m.LockedArena);
            Assert.IsTrue(c.Any(k => k.Kind == PrologueCommandKind.LockControls && k.Flag), "the beat's own lock");
            Assert.IsTrue(c.Any(k => k.Kind == PrologueCommandKind.Walls && k.Arena == PrologueArena.Hall && k.Flag));
            Assert.IsTrue(c.Any(k => k.Kind == PrologueCommandKind.RefillTea && Mathf.Approximately(k.Value, 2f)));
            PrologueCommand lead = c.Single(k => k.Kind == PrologueCommandKind.ElderLead);
            Assert.AreEqual(147f, lead.Value, 1e-4f);
            Assert.AreEqual(3f, lead.Value2, 1e-4f);
            PrologueCommand walk = c.Single(k => k.Kind == PrologueCommandKind.DiscipleMove);
            Assert.AreEqual(144f, walk.Value, 1e-4f);
            PrologueCommand p701 = c.Single(k => k.Kind == PrologueCommandKind.PlaySequence);
            Assert.AreEqual(PrologueBeatModel.KEY_ROOF_LEAD, p701.Key);
            CollectionAssert.AreEqual(new[] { "P7-01" }, p701.Lines);
            Assert.IsFalse(c.Any(k => k.Kind == PrologueCommandKind.Sound), "no crack yet");
        }

        [Test]
        public void Scene_InOrder_OnTheConfigTimes()
        {
            EnterHall();
            Run(1.0);
            _m.OnElderLeadArrived();
            Run(1.0);
            _m.OnLineTyped("P7-01"); // typed out last: t0 = now + 0.4
            double t0 = _clock.Now + _s.crackAfterTypedSeconds;
            Run(_s.crackAfterTypedSeconds + _s.beamHitSeconds + _s.kneelSeconds + 0.5);

            double crack = At(k => k.Kind == PrologueCommandKind.Sound && k.Sound == PrologueSound.BeamCrack);
            Assert.AreEqual(t0, crack, STEP + EPS, "crack at t0");
            Assert.AreEqual(crack, At(k => k.Kind == PrologueCommandKind.StopSequence && k.Key == PrologueBeatModel.KEY_ROOF_LEAD),
                EPS, "P7-01 cut at the crack");
            Assert.AreEqual(t0 + 0.3, At(k => k.Kind == PrologueCommandKind.Dust), STEP + EPS);
            double push = At(k => k.Kind == PrologueCommandKind.DiscipleMove && Mathf.Approximately(k.Value, 147f));
            Assert.AreEqual(t0 + 0.3, push, STEP + EPS);
            PrologueCommand dash = _log.First(e => e.c.Kind == PrologueCommandKind.DiscipleMove
                                                   && Mathf.Approximately(e.c.Value, 147f)).c;
            Assert.AreEqual(3f / 0.4f, dash.Value2, 1e-3f, "144 → 147 in 0.4 s");
            double pushed = At(k => k.Kind == PrologueCommandKind.ElderPushBack);
            Assert.AreEqual(t0 + 0.7, pushed, STEP + EPS);
            PrologueCommand elderPush = _log.First(e => e.c.Kind == PrologueCommandKind.ElderPushBack).c;
            Assert.AreEqual(2.5f, elderPush.Value, 1e-4f);
            Assert.Greater(elderPush.Value2, 0f, "to the right");
            double drop = At(k => k.Kind == PrologueCommandKind.ShowBeam);
            Assert.AreEqual(t0 + 0.8, drop, STEP + EPS);
            double hit = At(k => k.Kind == PrologueCommandKind.SetHealth);
            Assert.AreEqual(t0 + 1.0, hit, STEP + EPS);
            Assert.AreEqual(30f, _log.First(e => e.c.Kind == PrologueCommandKind.SetHealth).c.Value, 1e-4f);
            Assert.AreEqual(hit, At(k => k.Kind == PrologueCommandKind.Sound && k.Sound == PrologueSound.HitTaken), EPS);
            Assert.AreEqual(hit, At(k => k.Kind == PrologueCommandKind.Sound && k.Sound == PrologueSound.BeamFall), EPS);
            Assert.AreEqual(hit, At(k => k.Kind == PrologueCommandKind.Shake && k.Shake == ShakeKind.Hit), EPS);
            Assert.AreEqual(hit, At(k => k.Kind == PrologueCommandKind.Kneel), EPS);
            Assert.IsTrue(_log.Any(e => e.c.Kind == PrologueCommandKind.RefillTea && System.Math.Abs(e.at - hit) < EPS),
                "Tea 2 again at the beam (as at the start)");
            PrologueCommand roof = _log.First(e => e.c.Kind == PrologueCommandKind.PlaySequence
                                                   && e.c.Key == PrologueBeatModel.KEY_ROOF).c;
            CollectionAssert.AreEqual(new[] { "P7-05", "P7-02" }, roof.Lines);
            double back = At(k => k.Kind == PrologueCommandKind.LockControls && !k.Flag);
            Assert.AreEqual(t0 + 1.8, back, STEP + EPS, "controls back when the Disciple stands");
        }

        [Test]
        public void ElderLateAfterTheTyping_TheCrackWaitsForTheElder()
        {
            EnterHall();
            _m.OnLineTyped("P7-01");
            Run(2.0);
            Assert.IsFalse(Sent(k => k.Kind == PrologueCommandKind.Sound), "the Elder still walks");

            _m.OnElderLeadArrived();
            double arrived = _clock.Now;
            Run(1.0);

            Assert.AreEqual(arrived + _s.elderTurnSeconds,
                At(k => k.Kind == PrologueCommandKind.Sound && k.Sound == PrologueSound.BeamCrack), STEP + EPS);
        }

        [Test]
        public void P701EndsUnreported_StillCracks()
        {
            EnterHall();
            _m.OnElderLeadArrived();
            _m.OnSequenceFinished(PrologueBeatModel.KEY_ROOF_LEAD); // nothing shown: no LineTyped

            Run(1.0);

            Assert.IsTrue(Sent(k => k.Kind == PrologueCommandKind.Sound && k.Sound == PrologueSound.BeamCrack));
        }

        [Test]
        public void ControlsLocked_FromTheHallToTheStand_NoDrinkCountsBefore()
        {
            EnterHall();
            _m.OnElderLeadArrived();
            _m.OnLineTyped("P7-01");
            Run(_s.crackAfterTypedSeconds + _s.beamHitSeconds + 0.1);
            Assert.IsFalse(Sent(k => k.Kind == PrologueCommandKind.LockControls && !k.Flag), "kneeling");

            Run(_s.kneelSeconds);
            Assert.IsTrue(Sent(k => k.Kind == PrologueCommandKind.LockControls && !k.Flag));
            _m.OnDrank();
            Assert.IsTrue(Take().Any(k => k.Kind == PrologueCommandKind.PlaySequence && k.Key == PrologueBeatModel.KEY_BETTER));
            _m.OnSequenceFinished(PrologueBeatModel.KEY_BETTER);
            Assert.IsTrue(Take().Any(k => k.Kind == PrologueCommandKind.Walls && k.Arena == PrologueArena.Hall && !k.Flag));
            Assert.AreEqual(8, _m.Beat);
        }

        [Test]
        public void HealthSetOnceTo30_NeverZero()
        {
            EnterHall();
            _m.OnElderLeadArrived();
            _m.OnLineTyped("P7-01");
            Run(10.0);

            List<PrologueCommand> sets = _log.Select(e => e.c).Where(k => k.Kind == PrologueCommandKind.SetHealth).ToList();
            Assert.AreEqual(1, sets.Count);
            Assert.AreEqual(_s.beamHealth, (int)sets[0].Value);
            Assert.Greater(sets[0].Value, 0f);
        }

        [Test]
        public void JumpToSeven_MidScene_StartsItOver()
        {
            EnterHall();
            _m.OnElderLeadArrived();
            _m.OnLineTyped("P7-01");
            Run(_s.crackAfterTypedSeconds + 0.5); // cracked, pushing
            _log.Clear();

            List<PrologueCommand> c = EnterHall();
            Run(5.0);

            Assert.IsTrue(c.Any(k => k.Kind == PrologueCommandKind.ResetForJump));
            Assert.IsTrue(c.Any(k => k.Kind == PrologueCommandKind.ElderLead));
            Assert.IsTrue(c.Any(k => k.Kind == PrologueCommandKind.PlaySequence && k.Key == PrologueBeatModel.KEY_ROOF_LEAD));
            Assert.IsFalse(Sent(k => k.Kind == PrologueCommandKind.SetHealth), "the old timers are gone");
            Assert.IsFalse(Sent(k => k.Kind == PrologueCommandKind.Sound), "no crack before the new P7-01 and Elder");
        }
    }
}
