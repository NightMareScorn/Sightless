using System.Collections.Generic;
using NUnit.Framework;
using Sightless.Combat;
using Sightless.Dialogue;
using Sightless.Input;

namespace Sightless.Tests.Dialogue
{
    /// <summary>
    /// DEV-06 spec E (Q5–Q7): hits2 counts only the matching weapon, the icon from the 2nd hit, off after the first right
    /// answer, counted again after a reset; idle20 / idle10 (moving or jumping restarts), wait3, the action turns the icon
    /// off; timers wait while a dialogue locks; the key layout is the mouse one until a press, then the last one used.
    /// </summary>
    public class DialogueHintTrackerTests
    {
        private const double T = 100.0;

        private static readonly DialogueLine SABER_CALL = new DialogueLine("P2-03", DialogueSpeakerId.Elder, DialogueMode.Call,
            "Saber!", false, new DialogueHint(HintAction.Parry, HintCondition.Hits, 2));
        // DEV-28: ordinary weapons are all Parry; a Dodge hint is for a boss's dangerous attack (a made-up line here).
        private static readonly DialogueLine DANGER_CALL = new DialogueLine("X-01", DialogueSpeakerId.Elder, DialogueMode.Call,
            "Roll!", false, new DialogueHint(HintAction.Dodge, HintCondition.Hits, 2));
        private static readonly DialogueLine JUMP_LINE = new DialogueLine("P1-02", DialogueSpeakerId.Elder, DialogueMode.Talk,
            "To the gate! Over the cart!", true, new DialogueHint(HintAction.Jump, HintCondition.Idle, 20));
        private static readonly DialogueLine TAP_LINE = new DialogueLine("L0-04", DialogueSpeakerId.Master, DialogueMode.Talk,
            "Strike the ground. Listen where it answers.", false, new DialogueHint(HintAction.Tap, HintCondition.Idle, 10));
        private static readonly DialogueLine TEA_LINE = new DialogueLine("P7-02", DialogueSpeakerId.Elder, DialogueMode.Talk,
            "Drink. You are bleeding.", false, new DialogueHint(HintAction.Tea, HintCondition.Wait, 3));

        private static DialogueHintTracker Armed()
        {
            var h = new DialogueHintTracker();
            h.ArmHits(HintAction.Parry);
            h.ArmHits(HintAction.Dodge);
            h.ArmHits(HintAction.Strike);
            return h;
        }

        [Test]
        public void Hits2_IconFromSecondHit()
        {
            DialogueHintTracker h = Armed();
            h.OnPlayerHit(CombatResponse.Parry);
            Assert.IsFalse(h.ShowsIcon(SABER_CALL));
            h.OnPlayerHit(CombatResponse.Parry);
            Assert.IsTrue(h.ShowsIcon(SABER_CALL));
            Assert.AreEqual(2, h.HitsOf(HintAction.Parry));
        }

        [Test]
        public void Hits2_OtherWeaponDoesNotCount()
        {
            DialogueHintTracker h = Armed();
            h.OnPlayerHit(CombatResponse.Dodge);
            h.OnPlayerHit(CombatResponse.Dodge);
            Assert.IsFalse(h.ShowsIcon(SABER_CALL));
            Assert.IsTrue(h.ShowsIcon(DANGER_CALL));
            Assert.AreEqual(0, h.HitsOf(HintAction.Parry));
        }

        [Test]
        public void Hits2_NotArmed_NothingCounted()
        {
            var h = new DialogueHintTracker();
            h.OnPlayerHit(CombatResponse.Parry);
            h.OnPlayerHit(CombatResponse.Parry);
            Assert.IsFalse(h.ShowsIcon(SABER_CALL));
        }

        [Test]
        public void Hits2_RightAnswerTurnsIconOffForGood()
        {
            DialogueHintTracker h = Armed();
            h.OnPlayerHit(CombatResponse.Parry);
            h.OnPlayerHit(CombatResponse.Parry);
            h.OnCorrectAnswer(CombatResponse.Parry);
            Assert.IsFalse(h.ShowsIcon(SABER_CALL));
            h.OnPlayerHit(CombatResponse.Parry);
            h.OnPlayerHit(CombatResponse.Parry);
            Assert.IsFalse(h.ShowsIcon(SABER_CALL), "hits after the right answer do not bring it back");
            Assert.IsTrue(h.IsAnswered(HintAction.Parry));
        }

        [Test]
        public void Hits2_RightAnswerBeforeIcon_DoesNothing()
        {
            DialogueHintTracker h = Armed();
            h.OnPlayerHit(CombatResponse.Parry);
            h.OnCorrectAnswer(CombatResponse.Parry);
            h.OnPlayerHit(CombatResponse.Parry);
            Assert.IsTrue(h.ShowsIcon(SABER_CALL));
        }

        [Test]
        public void Hits2_RightAnswerToOtherWeapon_KeepsIcon()
        {
            DialogueHintTracker h = Armed();
            h.OnPlayerHit(CombatResponse.Parry);
            h.OnPlayerHit(CombatResponse.Parry);
            h.OnCorrectAnswer(CombatResponse.Strike);
            Assert.IsTrue(h.ShowsIcon(SABER_CALL));
        }

        [Test]
        public void ResetAll_CountsAgain()
        {
            DialogueHintTracker h = Armed();
            h.OnPlayerHit(CombatResponse.Parry);
            h.OnPlayerHit(CombatResponse.Parry);
            h.OnCorrectAnswer(CombatResponse.Parry);
            h.ResetAll();
            Assert.AreEqual(0, h.HitsOf(HintAction.Parry));
            h.OnPlayerHit(CombatResponse.Parry);
            Assert.IsFalse(h.ShowsIcon(SABER_CALL));
            h.OnPlayerHit(CombatResponse.Parry);
            Assert.IsTrue(h.ShowsIcon(SABER_CALL));
        }

        [Test]
        public void Idle10_RepeatsLineWithIcon_AndAgainEveryTenSeconds()
        {
            var h = new DialogueHintTracker();
            var repeats = new List<HintRepeat>();
            h.StartTimer(TAP_LINE, T);
            h.Tick(T + 9.9, false, repeats);
            CollectionAssert.IsEmpty(repeats);
            Assert.IsFalse(h.ShowsIcon(TAP_LINE));
            h.Tick(T + 10.0, false, repeats);
            Assert.AreEqual(1, repeats.Count);
            Assert.AreEqual("L0-04", repeats[0].LineId);
            Assert.AreEqual(HintAction.Tap, repeats[0].Action);
            Assert.IsTrue(h.ShowsIcon(TAP_LINE));
            h.Tick(T + 19.9, false, repeats);
            Assert.AreEqual(1, repeats.Count);
            h.Tick(T + 20.0, false, repeats);
            Assert.AreEqual(2, repeats.Count);
        }

        [Test]
        public void Idle_MovingOrJumpingRestartsIt()
        {
            var h = new DialogueHintTracker();
            var repeats = new List<HintRepeat>();
            h.StartTimer(TAP_LINE, T);
            h.OnIdleBreak(T + 8.0);
            h.Tick(T + 17.9, false, repeats);
            CollectionAssert.IsEmpty(repeats);
            h.Tick(T + 18.0, false, repeats);
            Assert.AreEqual(1, repeats.Count);
        }

        [Test]
        public void Idle_ActionTurnsIconOffAndStopsRepeats()
        {
            var h = new DialogueHintTracker();
            var repeats = new List<HintRepeat>();
            h.StartTimer(TAP_LINE, T);
            h.Tick(T + 10.0, false, repeats);
            h.OnAction(HintAction.Tap);
            Assert.IsFalse(h.ShowsIcon(TAP_LINE));
            h.Tick(T + 30.0, false, repeats);
            Assert.AreEqual(1, repeats.Count);
            Assert.IsFalse(h.HasTimer("L0-04"));
        }

        [Test]
        public void Idle20_WaitsWhileDialogueLocks()
        {
            var h = new DialogueHintTracker();
            var repeats = new List<HintRepeat>();
            h.StartTimer(JUMP_LINE, T);
            h.Tick(T + 25.0, true, repeats); // still in the locked P1-01 → P1-02 sequence
            CollectionAssert.IsEmpty(repeats);
            h.Tick(T + 26.0, false, repeats); // lock ended: counting starts now
            h.Tick(T + 45.9, false, repeats);
            CollectionAssert.IsEmpty(repeats);
            h.Tick(T + 46.0, false, repeats);
            Assert.AreEqual(1, repeats.Count);
            Assert.IsTrue(h.ShowsIcon(JUMP_LINE));
        }

        [Test]
        public void Wait3_IconAfterThreeSeconds_Once()
        {
            var h = new DialogueHintTracker();
            var repeats = new List<HintRepeat>();
            h.StartTimer(TEA_LINE, T);
            h.OnIdleBreak(T + 2.0); // moving does not matter for wait
            h.Tick(T + 2.9, false, repeats);
            Assert.IsFalse(h.ShowsIcon(TEA_LINE));
            h.Tick(T + 3.0, false, repeats);
            Assert.IsTrue(h.ShowsIcon(TEA_LINE));
            h.Tick(T + 30.0, false, repeats);
            Assert.AreEqual(1, repeats.Count, "shown again only once");
        }

        [Test]
        public void Wait3_DrinkingTurnsIconOff()
        {
            var h = new DialogueHintTracker();
            h.StartTimer(TEA_LINE, T);
            h.Tick(T + 3.0, false, null);
            h.OnAction(HintAction.Tea);
            Assert.IsFalse(h.ShowsIcon(TEA_LINE));
        }

        [Test]
        public void Wait3_DrinkingBeforeThreeSeconds_NoIcon()
        {
            var h = new DialogueHintTracker();
            var repeats = new List<HintRepeat>();
            h.StartTimer(TEA_LINE, T);
            h.OnAction(HintAction.Tea);
            h.Tick(T + 5.0, false, repeats);
            CollectionAssert.IsEmpty(repeats);
            Assert.IsFalse(h.ShowsIcon(TEA_LINE));
        }

        [Test]
        public void ActionFor_MapsWeaponsToResponses()
        {
            Assert.AreEqual(HintAction.Parry, DialogueHintTracker.ActionFor(CombatResponse.Parry));
            Assert.AreEqual(HintAction.Dodge, DialogueHintTracker.ActionFor(CombatResponse.Dodge));
            Assert.AreEqual(HintAction.Strike, DialogueHintTracker.ActionFor(CombatResponse.Strike));
        }

        [Test]
        public void KeyLayout_MouseUntilAPress()
        {
            var k = new KeyLayoutTracker();
            Assert.AreEqual(KeyLayout.Mouse, k.Current);
            Assert.IsFalse(k.HasSeenPress);
        }

        [Test]
        public void KeyLayout_FollowsLastPress()
        {
            var k = new KeyLayoutTracker();
            k.Note(KeyLayout.Jkl);
            Assert.AreEqual(KeyLayout.Jkl, k.Current);
            k.Note(KeyLayout.Mouse);
            Assert.AreEqual(KeyLayout.Mouse, k.Current);
            k.Note(KeyLayout.Jkl);
            Assert.AreEqual(KeyLayout.Jkl, k.Current);
        }

        [Test]
        public void KeyLayout_PressFromNeitherLayout_Ignored()
        {
            var k = new KeyLayoutTracker();
            k.Note(KeyLayout.Jkl);
            k.Note(null);
            Assert.AreEqual(KeyLayout.Jkl, k.Current);
        }
    }
}
