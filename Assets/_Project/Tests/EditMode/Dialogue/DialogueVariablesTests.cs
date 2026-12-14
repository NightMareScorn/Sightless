using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Sightless.Combat;
using Sightless.Dialogue;
using UnityEngine;
using UnityEngine.TestTools;

namespace Sightless.Tests.Dialogue
{
    /// <summary>DEV-06 spec A: {weapon} / {side} / {cue} are filled; a missing one is reported, kept in the text, no crash.</summary>
    public class DialogueVariablesTests
    {
        private static DialogueVocabulary Vocabulary()
        {
            var v = new DialogueVocabulary { Left = "left", Right = "right" };
            v.Weapons.Add(new DialogueVocabulary.WeaponWords
            {
                attackName = "Saber", weapon = "Saber", cue = "blade leaving the sheath",
                hitsWords = new[] { "one slash", "two slashes", "three slashes" },
            });
            v.Weapons.Add(new DialogueVocabulary.WeaponWords
                { attackName = "Spear", weapon = "Spear", cue = "spinning spear", hitsWords = new[] { "one thrust", "two thrusts" } });
            v.Weapons.Add(new DialogueVocabulary.WeaponWords
            {
                attackName = "Darts", weapon = "Darts", cue = "jingling darts",
                hitsWords = new[] { "one throw", "two throws", "three throws" },
            });
            return v;
        }

        [Test]
        public void Fill_AllGiven_Replaced()
        {
            var values = new Dictionary<string, string> { ["weapon"] = "Spear", ["side"] = "right" };
            string s = DialogueVariables.Fill("{weapon} — from the {side}!", values, out List<string> missing);
            Assert.AreEqual("Spear — from the right!", s);
            CollectionAssert.IsEmpty(missing);
        }

        [Test]
        public void Fill_Missing_KeptAndListedOnce()
        {
            var values = new Dictionary<string, string> { ["side"] = "left" };
            string s = DialogueVariables.Fill("{weapon} {weapon} {side} {cue}", values, out List<string> missing);
            Assert.AreEqual("{weapon} {weapon} left {cue}", s);
            CollectionAssert.AreEqual(new[] { "weapon", "cue" }, missing);
        }

        [Test]
        public void Fill_NullValuesAndNoVariables_NoCrash()
        {
            Assert.AreEqual("Saber!", DialogueVariables.Fill("Saber!", null, out List<string> m1));
            CollectionAssert.IsEmpty(m1);
            Assert.AreEqual("{side}", DialogueVariables.Fill("{side}", null, out List<string> m2));
            CollectionAssert.AreEqual(new[] { "side" }, m2);
            Assert.AreEqual("a { b", DialogueVariables.Fill("a { b", null, out _));
        }

        [Test]
        public void FillOrReport_Missing_LogsOneError()
        {
            LogAssert.Expect(LogType.Error, new Regex(@"S2-01: no value for \{weapon\}"));
            string s = DialogueVariables.FillOrReport("S2-01", "{weapon} — from the {side}!",
                new Dictionary<string, string> { ["side"] = "left" });
            Assert.AreEqual("{weapon} — from the left!", s);
            LogAssert.NoUnexpectedReceived();
        }

        [TestCase("Saber", "The Saber keeps finding you. Listen for the blade leaving the sheath.")]
        [TestCase("Spear", "The Spear keeps finding you. Listen for the spinning spear.")]
        [TestCase("Darts", "The Darts keeps finding you. Listen for the jingling darts.")]
        public void ForAttack_CueFollowsWeapon(string attackName, string expected)
        {
            Dictionary<string, string> values = DialogueVariables.ForAttack(attackName, CombatSide.Left, 1, Vocabulary());
            string s = DialogueVariables.Fill("The {weapon} keeps finding you. Listen for the {cue}.", values,
                out List<string> missing);
            Assert.AreEqual(expected, s);
            CollectionAssert.IsEmpty(missing);
        }

        [Test]
        public void ForAttack_SideWord()
        {
            Assert.AreEqual("right", DialogueVariables.ForAttack("Saber", CombatSide.Right, 1, Vocabulary())["side"]);
            Assert.AreEqual("left", DialogueVariables.ForAttack("Saber", CombatSide.Left, 1, Vocabulary())["side"]);
        }

        [TestCase("Spear", CombatSide.Right, 2, "{weapon}, {hits} — from the {side}!", "Spear, two thrusts — from the right!")]
        [TestCase("Saber", CombatSide.Left, 3, "{weapon}, {hits} — from the {side}!", "Saber, three slashes — from the left!")]
        [TestCase("Darts", CombatSide.Left, 2, "Darts, {hits} — from above, {side}!", "Darts, two throws — from above, left!")]
        public void ForAttack_HitsWords_FillTheComboReminder(string attackName, CombatSide side, int hits, string template,
            string expected)
        {
            // Arrange
            Dictionary<string, string> values = DialogueVariables.ForAttack(attackName, side, hits, Vocabulary());

            // Act
            string s = DialogueVariables.Fill(template, values, out List<string> missing);

            // Assert
            Assert.AreEqual(expected, s);
            CollectionAssert.IsEmpty(missing);
        }

        [TestCase(0)]
        [TestCase(3)]
        public void ForAttack_HitsOutOfItsWords_LeavesHitsOut(int hits)
        {
            Assert.IsFalse(DialogueVariables.ForAttack("Spear", CombatSide.Left, hits, Vocabulary()).ContainsKey("hits"));
        }

        [Test]
        public void ForAttack_SameResponseDifferentAttacks_DifferentWords()
        {
            Assert.AreEqual("Saber", DialogueVariables.ForAttack("Saber", CombatSide.Left, 1, Vocabulary())["weapon"]);
            Assert.AreEqual("Darts", DialogueVariables.ForAttack("Darts", CombatSide.Left, 1, Vocabulary())["weapon"]);
        }

        [TestCase("Saber", 1, "S2-01")]
        [TestCase("Spear", 1, "S2-01")]
        [TestCase("Darts", 1, "S2-02")]
        [TestCase("Saber", 3, "S2-03")]
        [TestCase("Spear", 2, "S2-03")]
        [TestCase("Darts", 2, "S2-04")]
        public void HitCallId_OneHitOrACombo(string attackName, int hits, string expected)
        {
            Assert.AreEqual(expected, DialogueSandboxKeys.HitCallId(attackName, hits));
        }

        [Test]
        public void ForAttack_NoVocabulary_EmptyNotNull()
        {
            CollectionAssert.IsEmpty(DialogueVariables.ForAttack("Saber", CombatSide.Left, 1, null));
        }
    }
}
