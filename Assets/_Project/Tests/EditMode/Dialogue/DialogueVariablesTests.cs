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
                { response = CombatResponse.Parry, weapon = "Saber", cue = "blade leaving the sheath" });
            v.Weapons.Add(new DialogueVocabulary.WeaponWords
                { response = CombatResponse.Dodge, weapon = "Spear", cue = "spinning spear" });
            v.Weapons.Add(new DialogueVocabulary.WeaponWords
                { response = CombatResponse.Strike, weapon = "Darts", cue = "jingling darts" });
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

        [TestCase(CombatResponse.Parry, "The Saber keeps finding you. Listen for the blade leaving the sheath.")]
        [TestCase(CombatResponse.Dodge, "The Spear keeps finding you. Listen for the spinning spear.")]
        [TestCase(CombatResponse.Strike, "The Darts keeps finding you. Listen for the jingling darts.")]
        public void ForAttack_CueFollowsWeapon(CombatResponse response, string expected)
        {
            Dictionary<string, string> values = DialogueVariables.ForAttack(response, CombatSide.Left, Vocabulary());
            string s = DialogueVariables.Fill("The {weapon} keeps finding you. Listen for the {cue}.", values,
                out List<string> missing);
            Assert.AreEqual(expected, s);
            CollectionAssert.IsEmpty(missing);
        }

        [Test]
        public void ForAttack_SideWord()
        {
            Assert.AreEqual("right", DialogueVariables.ForAttack(CombatResponse.Parry, CombatSide.Right, Vocabulary())["side"]);
            Assert.AreEqual("left", DialogueVariables.ForAttack(CombatResponse.Parry, CombatSide.Left, Vocabulary())["side"]);
        }

        [Test]
        public void ForAttack_NoVocabulary_EmptyNotNull()
        {
            CollectionAssert.IsEmpty(DialogueVariables.ForAttack(CombatResponse.Parry, CombatSide.Left, null));
        }
    }
}
