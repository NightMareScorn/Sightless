using System.Collections.Generic;
using NUnit.Framework;
using Sightless.Dialogue;

namespace Sightless.Tests.Dialogue
{
    /// <summary>
    /// DEV-06 spec B, C (Q11, Q15): first press shows all, second moves on; holding 1 s skips only lines read before;
    /// TEACH moves on 1.2 s after complete; TALK lock = no closes 2.5 s after complete; lock = yes locks until the
    /// sequence ends; CHOICE returns the right index (A / D, confirm, Answer); CALL times out after 1.0 s, never locks and a
    /// new one replaces the old.
    /// </summary>
    public class DialogueSequenceTests
    {
        private const double T = 10.0;
        private const double FRAME = 1.0 / 60.0;

        private static DialogueLine Talk(string id, string text, bool locks) =>
            new DialogueLine(id, DialogueSpeakerId.Master, DialogueMode.Talk, text, locks);

        private static DialogueLine Teach(string id, string text) =>
            new DialogueLine(id, DialogueSpeakerId.Elder, DialogueMode.Teach, text, false);

        private static DialogueLine Choice(string id, params string[] labels) =>
            new DialogueLine(id, DialogueSpeakerId.Master, DialogueMode.Choice, "Sign the Vow?", true, default, labels);

        private static DialogueSequence NewSequence(ReadLineSet read = null) =>
            new DialogueSequence(DialogueSettings.Default, read);

        /// <summary>Ticks every frame from <paramref name="from"/> to <paramref name="to"/>; returns the blips.</summary>
        private static int Run(DialogueSequence s, double from, double to, bool held = false)
        {
            int blips = 0;
            for (double t = from; t <= to + 1e-9; t += FRAME) blips += s.Tick(t, held);
            return blips;
        }

        [Test]
        public void Press_FirstShowsAll_SecondMovesOn()
        {
            DialogueSequence s = NewSequence();
            s.Play(new[] { Talk("H1-01", "I found you in the ashes.", true), Talk("H1-02", "Your ears did not.", true) }, T);
            s.Tick(T + 0.1, false);
            Assert.AreEqual(4, s.VisibleCount(T + 0.1));

            s.PressAdvance(T + 0.1);
            Assert.AreEqual("I found you in the ashes.", s.VisibleText(T + 0.1));
            Assert.AreEqual("H1-01", s.Current.Id);
            Assert.AreEqual(0, Run(s, T + 0.1, T + 0.5), "blips stop once revealed");

            s.PressAdvance(T + 0.5);
            Assert.AreEqual("H1-02", s.Current.Id);
            Assert.AreEqual(0, s.VisibleCount(T + 0.5));
        }

        [Test]
        public void Press_LastLine_ClosesAndRaisesFinished()
        {
            DialogueSequence s = NewSequence();
            int finished = 0;
            s.Finished += () => finished++;
            s.Play(new[] { Talk("H1-03", "Come.", true) }, T);
            Run(s, T, T + 1.0);
            s.PressAdvance(T + 1.0);
            Assert.IsFalse(s.IsActive);
            Assert.AreEqual(1, finished);
        }

        [Test]
        public void TypedTalk_SaberHasThreeBlips()
        {
            DialogueSequence s = NewSequence();
            s.Play(new[] { Talk("X", "Saber!", true) }, T);
            Assert.AreEqual(3, Run(s, T, T + 1.0));
        }

        [Test]
        public void LockYes_LocksUntilTheWholeSequenceEnds()
        {
            DialogueSequence s = NewSequence();
            s.Play(new[] { Talk("H1-01", "A.", true), Talk("H1-02", "B.", true), Talk("H1-03", "C.", true) }, T);
            Assert.IsTrue(s.IsLocking);
            Run(s, T, T + 0.2);
            s.PressAdvance(T + 0.2);
            Assert.IsTrue(s.IsLocking, "between lines");
            Run(s, T + 0.2, T + 30.0);
            Assert.IsTrue(s.IsLocking, "a locked TALK never closes by itself");
            s.PressAdvance(T + 30.0);
            s.Tick(T + 30.1, false);
            s.PressAdvance(T + 30.2);
            Assert.IsFalse(s.IsActive);
            Assert.IsFalse(s.IsLocking);
        }

        [Test]
        public void TalkLockNo_ClosesTwoAndAHalfSecondsAfterComplete()
        {
            DialogueSequence s = NewSequence();
            const string text = "Rest here when you are hurt."; // 28 characters: complete at 0.7 s
            s.Play(new[] { Talk("H1-05", text, false) }, T);
            Assert.IsFalse(s.IsLocking);
            Run(s, T, T + 0.7 + 2.5 - 0.02);
            Assert.IsTrue(s.IsActive);
            Run(s, T + 0.7 + 2.5 - 0.01, T + 0.7 + 2.5 + 0.02);
            Assert.IsFalse(s.IsActive);
        }

        [Test]
        public void Teach_MovesOnOnePointTwoSecondsAfterComplete()
        {
            DialogueSequence s = NewSequence();
            s.Play(new[] { Teach("P2-01", "Hear the steel leave its sheath?"), Teach("P2-02", "Meet the blade!") }, T);
            double complete = T + 32 / 40.0;
            s.Tick(complete, false);
            Assert.AreEqual("P2-01", s.Current.Id);
            s.Tick(complete + 1.19, false);
            Assert.AreEqual("P2-01", s.Current.Id);
            s.Tick(complete + 1.2, false);
            Assert.AreEqual("P2-02", s.Current.Id);
        }

        [Test]
        public void Teach_PressShowsAllButDoesNotSkip()
        {
            DialogueSequence s = NewSequence();
            s.Play(new[] { Teach("P2-01", "Hear the steel leave its sheath?"), Teach("P2-02", "Meet the blade!") }, T);
            s.PressAdvance(T + 0.1);
            Assert.IsTrue(s.IsLineComplete(T + 0.1));
            s.PressAdvance(T + 0.2);
            Assert.AreEqual("P2-01", s.Current.Id);
            s.Tick(T + 0.1 + 1.2, false);
            Assert.AreEqual("P2-02", s.Current.Id);
        }

        [Test]
        public void HoldOneSecond_SkipsReadLinesAndStopsAtUnread()
        {
            var read = new ReadLineSet();
            read.Add("L0-01");
            read.Add("L0-02");
            DialogueSequence s = NewSequence(read);
            s.Play(new[] { Talk("L0-01", "One.", true), Talk("L0-02", "Two.", true), Talk("L0-03", "Three.", true),
                Talk("L0-04", "Four.", true) }, T);
            read.Add("L0-04");

            s.PressAdvance(T);
            Run(s, T, T + 0.98, held: true);
            Assert.AreEqual("L0-01", s.Current.Id, "not before 1 s");
            Run(s, T + 0.99, T + 1.02, held: true);
            Assert.AreEqual("L0-03", s.Current.Id, "stops at the first unread line");
            Run(s, T + 1.02, T + 3.0, held: true);
            Assert.AreEqual("L0-03", s.Current.Id, "an unread line is not skipped while holding on");
        }

        [Test]
        public void HoldOneSecond_UnreadLine_NotSkippedEvenOnceShown()
        {
            DialogueSequence s = NewSequence();
            s.Play(new[] { Talk("S1-03", "Strike with each tick.", true), Talk("S1-04", "Late.", true) }, T);
            s.PressAdvance(T + 0.05); // shows all: read from now on, but it was not read when the hold began
            Run(s, T + 0.05, T + 2.0, held: true);
            Assert.AreEqual("S1-03", s.Current.Id);
        }

        [Test]
        public void HoldOneSecond_AllRead_EndsTheSequenceAndUnlocks()
        {
            var read = new ReadLineSet();
            foreach (string id in new[] { "H1-01", "H1-02", "H1-03" }) read.Add(id);
            DialogueSequence s = NewSequence(read);
            int finished = 0;
            s.Finished += () => finished++;
            s.Play(new[] { Talk("H1-01", "A.", true), Talk("H1-02", "B.", true), Talk("H1-03", "C.", true) }, T);
            s.PressAdvance(T);
            Run(s, T, T + 1.05, held: true);
            Assert.IsFalse(s.IsActive);
            Assert.IsFalse(s.IsLocking);
            Assert.AreEqual(1, finished);
        }

        [Test]
        public void HoldOneSecond_ReleasedEarly_NothingSkipped()
        {
            var read = new ReadLineSet();
            read.Add("A");
            DialogueSequence s = NewSequence(read);
            s.Play(new[] { Talk("A", "One.", true), Talk("B", "Two.", true) }, T);
            s.PressAdvance(T);
            Run(s, T, T + 0.5, held: true);
            s.Tick(T + 0.52, false);
            Run(s, T + 0.53, T + 2.0, held: true);
            Assert.AreEqual("A", s.Current.Id);
        }

        [Test]
        public void HoldOneSecond_NeverSkipsAChoice()
        {
            var read = new ReadLineSet();
            read.Add("V0-01");
            read.Add("V2-01");
            DialogueSequence s = NewSequence(read);
            s.Play(new[] { Talk("V0-01", "A Vow cannot be undone.", true), Choice("V2-01", "Sign", "Not yet") }, T);
            s.PressAdvance(T);
            Run(s, T, T + 1.05, held: true);
            Assert.AreEqual("V2-01", s.Current.Id);
        }

        [Test]
        public void LinesBecomeReadWhenFullyShown()
        {
            var read = new ReadLineSet();
            DialogueSequence s = NewSequence(read);
            s.Play(new[] { Talk("A", "Hello there.", true) }, T);
            s.Tick(T + 0.1, false);
            Assert.IsFalse(read.Contains("A"));
            s.Tick(T + 1.0, false);
            Assert.IsTrue(read.Contains("A"));
        }

        [Test]
        public void Choice_ADAndConfirm_ReturnsIndex()
        {
            DialogueSequence s = NewSequence();
            var made = new List<int>();
            s.ChoiceMade += (l, i) => made.Add(i);
            s.Play(new[] { Choice("V2-01", "Sign", "Not yet") }, T);

            s.MoveChoice(+1, T + 0.1);
            Assert.AreEqual(0, s.ChoiceIndex, "no buttons while typing");
            s.Tick(T + 1.0, false);
            Assert.IsTrue(s.ShowsChoiceButtons(T + 1.0));
            s.MoveChoice(+1, T + 1.0);
            Assert.AreEqual(1, s.ChoiceIndex);
            s.MoveChoice(+1, T + 1.0);
            Assert.AreEqual(1, s.ChoiceIndex);
            s.PressAdvance(T + 1.1);
            CollectionAssert.AreEqual(new[] { 1 }, made);
            Assert.IsFalse(s.IsActive);
        }

        [Test]
        public void Choice_LeftThenConfirm_ReturnsZero()
        {
            DialogueSequence s = NewSequence();
            int answer = -1;
            s.ChoiceMade += (l, i) => answer = i;
            s.Play(new[] { Choice("V1-01", "Sign", "Not yet") }, T);
            s.Tick(T + 1.0, false);
            s.MoveChoice(+1, T + 1.0);
            s.MoveChoice(-1, T + 1.0);
            Assert.IsTrue(s.ConfirmChoice(T + 1.1));
            Assert.AreEqual(0, answer);
        }

        [Test]
        public void Choice_FirstPressWhileTyping_OnlyShowsAll()
        {
            DialogueSequence s = NewSequence();
            int made = 0;
            s.ChoiceMade += (l, i) => made++;
            s.Play(new[] { Choice("V3-01", "Sign", "Not yet") }, T);
            s.PressAdvance(T + 0.05);
            Assert.AreEqual(0, made);
            Assert.IsTrue(s.ShowsChoiceButtons(T + 0.05));
        }

        [Test]
        public void Choice_Answer_ClickedButton()
        {
            DialogueSequence s = NewSequence();
            int answer = -1;
            s.ChoiceMade += (l, i) => answer = i;
            s.Play(new[] { Choice("S1-02", "Swap channels", "Keep"), Talk("S1-03", "Strike with each tick.", true) }, T);
            s.Tick(T + 1.0, false);
            Assert.IsFalse(s.Answer(2, T + 1.0));
            Assert.IsTrue(s.Answer(1, T + 1.0));
            Assert.AreEqual(1, answer);
            Assert.AreEqual("S1-03", s.Current.Id);
        }

        [Test]
        public void ChoiceWithoutLabels_PressDoesNothing_CallerAnswers()
        {
            DialogueSequence s = NewSequence();
            int answer = -1;
            s.ChoiceMade += (l, i) => answer = i;
            s.Play(new[] { new DialogueLine("S1-01", DialogueSpeakerId.System, DialogueMode.Choice,
                "Put on your headphones. Strike toward the bell.", true) }, T);
            Run(s, T, T + 3.0);
            Assert.IsFalse(s.ShowsChoiceButtons(T + 3.0));
            s.PressAdvance(T + 3.0);
            Assert.IsTrue(s.IsActive);
            Assert.IsTrue(s.Answer(1, T + 3.1));
            Assert.AreEqual(1, answer);
            Assert.IsFalse(s.IsActive);
        }

        [Test]
        public void CapturesInteract_WhileABoxIsUp()
        {
            DialogueSequence s = NewSequence();
            Assert.IsFalse(s.CapturesInteract);
            s.Play(new[] { Talk("H1-04", "Not yet.", false) }, T);
            Assert.IsTrue(s.CapturesInteract);
        }

        [Test]
        public void Call_TimesOutAfterOneSecond_NeverLocks()
        {
            var call = new CallChannel { Seconds = 1f };
            var line = new DialogueLine("P2-03", DialogueSpeakerId.Elder, DialogueMode.Call, "Saber!", false);
            int hidden = 0;
            call.Hidden += () => hidden++;
            call.Show(line, T);
            Assert.IsFalse(call.IsLocking);
            call.Tick(T + 0.99);
            Assert.AreSame(line, call.Current);
            call.Tick(T + 1.0);
            Assert.IsNull(call.Current);
            Assert.AreEqual(1, hidden);
        }

        [Test]
        public void Call_NewReplacesOldAtOnce()
        {
            var call = new CallChannel { Seconds = 1f };
            var saber = new DialogueLine("P2-03", DialogueSpeakerId.Elder, DialogueMode.Call, "Saber!", false);
            var spear = new DialogueLine("P4-03", DialogueSpeakerId.Elder, DialogueMode.Call, "Spear!", false);
            call.Show(saber, T);
            call.Show(spear, T + 0.5);
            Assert.AreSame(spear, call.Current);
            call.Tick(T + 1.2);
            Assert.AreSame(spear, call.Current, "the new CALL has its own full second");
            call.Tick(T + 1.5);
            Assert.IsNull(call.Current);
        }

        [Test]
        public void CallInsideSequence_OneBlipAndMovesOnAfterOneSecond()
        {
            DialogueSequence s = NewSequence();
            s.Play(new[] { new DialogueLine("P0-01", DialogueSpeakerId.Elder, DialogueMode.Call, "Up! Again.", false) }, T);
            Assert.AreEqual("Up! Again.", s.VisibleText(T));
            Assert.AreEqual(1, Run(s, T, T + 0.9));
            Assert.IsTrue(s.IsActive);
            s.Tick(T + 1.0, false);
            Assert.IsFalse(s.IsActive);
        }

        [Test]
        public void Play_ReplacesTheRunningSequence()
        {
            DialogueSequence s = NewSequence();
            int finished = 0;
            s.Finished += () => finished++;
            s.Play(new[] { Talk("A", "One.", true) }, T);
            s.Play(new[] { Talk("B", "Two.", false) }, T + 0.1);
            Assert.AreEqual("B", s.Current.Id);
            Assert.IsFalse(s.IsLocking);
            Assert.AreEqual(0, finished);
        }
    }
}
