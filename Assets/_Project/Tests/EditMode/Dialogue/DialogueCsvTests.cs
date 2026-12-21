using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Sightless.Dialogue;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.Dialogue
{
    /// <summary>
    /// DEV-06 spec A: the committed table reads whole (77 lines with LD-01's P0-02 and P7-05 and DEV-28's S2-03 and S2-04, ids unique, speakers / modes valid, every hint parses,
    /// every CHOICE but S1-01 has two labels) and the CSV reader handles quotes, commas, BOM and CRLF.
    /// </summary>
    public class DialogueCsvTests
    {
        private const string TABLE = "Assets/_Project/Data/Dialogue/dialogue_mvp.csv";

        private static List<DialogueLine> LoadTable(out List<string> errors)
        {
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(TABLE);
            Assert.IsNotNull(asset, TABLE);
            errors = new List<string>();
            return DialogueCsv.ParseLines(asset.text, errors);
        }

        private static DialogueLine Line(List<DialogueLine> lines, string id) => lines.Single(l => l.Id == id);

        [Test]
        public void Table_HasEveryLineAndNoErrors()
        {
            List<DialogueLine> lines = LoadTable(out List<string> errors);
            CollectionAssert.IsEmpty(errors, string.Join("\n", errors));
            Assert.AreEqual(78, lines.Count);
        }

        [Test]
        public void Table_IdsAreUnique()
        {
            List<DialogueLine> lines = LoadTable(out _);
            Assert.AreEqual(lines.Count, lines.Select(l => l.Id).Distinct().Count());
        }

        [Test]
        public void Table_HeaderHasChoicesRightAfterHint()
        {
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(TABLE);
            List<DialogueCsvRow> rows = DialogueCsv.ReadRows(asset.text, null);
            CollectionAssert.AreEqual(new[] { "id", "speaker", "mode", "text", "lock", "hint", "choices", "trigger", "notes" },
                rows[0].Cells);
            Assert.IsTrue(rows.All(r => r.Cells.Length == 9), "every row has 9 cells");
        }

        [Test]
        public void Table_FileIsUtf8WithoutBom()
        {
            byte[] bytes = System.IO.File.ReadAllBytes(TABLE);
            Assert.IsFalse(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF);
        }

        [Test]
        public void Table_SpeakersAndModesCounted()
        {
            List<DialogueLine> lines = LoadTable(out _);
            Assert.AreEqual(11, lines.Count(l => l.Speaker == DialogueSpeakerId.System));
            Assert.AreEqual(33, lines.Count(l => l.Speaker == DialogueSpeakerId.Elder));
            Assert.AreEqual(33, lines.Count(l => l.Speaker == DialogueSpeakerId.Master));
            Assert.AreEqual(1, lines.Count(l => l.Speaker == DialogueSpeakerId.Disciple));
            Assert.AreEqual(6, lines.Count(l => l.Mode == DialogueMode.Choice));
            Assert.AreEqual(7, lines.Count(l => l.Mode == DialogueMode.Teach));
            Assert.AreEqual(18, lines.Count(l => l.Mode == DialogueMode.Call));
            Assert.AreEqual(47, lines.Count(l => l.Mode == DialogueMode.Talk));
        }

        [Test]
        public void Table_HintsParse()
        {
            List<DialogueLine> lines = LoadTable(out _);
            Assert.AreEqual(new DialogueHint(HintAction.Parry, HintCondition.Hits, 2), Line(lines, "P2-03").Hint);
            // DEV-28: the Spear and the Darts are answered by Parry too.
            Assert.AreEqual(new DialogueHint(HintAction.Parry, HintCondition.Hits, 2), Line(lines, "P4-03").Hint);
            Assert.AreEqual(new DialogueHint(HintAction.Parry, HintCondition.Hits, 2), Line(lines, "P5-03").Hint);
            Assert.AreEqual(new DialogueHint(HintAction.Jump, HintCondition.Idle, 20), Line(lines, "P1-02").Hint);
            Assert.AreEqual(new DialogueHint(HintAction.Tap, HintCondition.Idle, 10), Line(lines, "L0-04").Hint);
            Assert.AreEqual(new DialogueHint(HintAction.Tea, HintCondition.Wait, 3), Line(lines, "P7-02").Hint);
            Assert.AreEqual(7, lines.Count(l => l.Hint.HasHint));
            Assert.IsFalse(Line(lines, "P2-01").Hint.HasHint);
        }

        [Test]
        public void Table_EveryChoiceButS101HasTwoLabels()
        {
            List<DialogueLine> lines = LoadTable(out _);
            foreach (DialogueLine l in lines.Where(l => l.Mode == DialogueMode.Choice))
            {
                if (l.Id == "S1-01") CollectionAssert.IsEmpty(l.ChoiceLabels, "S1-01 is answered by the caller (Q2)");
                else Assert.AreEqual(2, l.ChoiceLabels.Length, l.Id);
            }
            CollectionAssert.AreEqual(new[] { "Sign", "Not yet" }, Line(lines, "V2-01").ChoiceLabels);
            CollectionAssert.AreEqual(new[] { "Swap channels", "Keep" }, Line(lines, "S1-02").ChoiceLabels);
            CollectionAssert.AreEqual(new[] { "Open my eyes a little", "I'll keep listening" },
                Line(lines, "S3-01").ChoiceLabels);
            Assert.IsTrue(lines.Where(l => l.Mode != DialogueMode.Choice).All(l => l.ChoiceLabels.Length == 0));
        }

        [Test]
        public void Table_TextKeptVerbatim()
        {
            List<DialogueLine> lines = LoadTable(out _);
            Assert.AreEqual("Now, while he staggers!", Line(lines, "P3-01").Text);
            Assert.AreEqual("That flute… The Sect Leader is here.", Line(lines, "P8-01").Text);
            Assert.AreEqual("{weapon} — from the {side}!", Line(lines, "S2-01").Text);
            Assert.AreEqual("Darts — from above, {side}!", Line(lines, "S2-02").Text);
            Assert.AreEqual("{weapon}, {hits} — from the {side}!", Line(lines, "S2-03").Text);
            Assert.AreEqual("Darts, {hits} — from above, {side}!", Line(lines, "S2-04").Text);
            Assert.AreEqual("Hear the spear spin? Each turn is a thrust.", Line(lines, "P4-01").Text);
            Assert.AreEqual("The spear turns before each thrust. Count, and meet them all!", Line(lines, "P4-02").Text);
            Assert.AreEqual("He reels! Strike!", Line(lines, "P4-04").Text);
            Assert.AreEqual("Darts, from above! Turn them back.", Line(lines, "P5-01").Text);
            Assert.AreEqual("Meet them as they reach you.", Line(lines, "P5-02").Text);
            Assert.AreEqual("His own darts! Good.", Line(lines, "P5-04").Text);
            Assert.AreEqual("Would you open your eyes, just a little?", Line(lines, "S3-01").Text);
        }

        [Test]
        public void Table_LockColumnRead()
        {
            List<DialogueLine> lines = LoadTable(out _);
            Assert.IsTrue(Line(lines, "H1-01").LocksControls);
            // LD-02: the Master's opening, three locked lines; H1-04 and H1-05 are gone with the Hub.
            Assert.AreEqual("Your eyes see only the swing now. Your ears must count the blows.", Line(lines, "H1-02").Text);
            Assert.AreEqual("Go. The courtyard gate is open.", Line(lines, "H1-03").Text);
            Assert.IsTrue(Line(lines, "H1-02").LocksControls && Line(lines, "H1-03").LocksControls);
            Assert.IsFalse(lines.Any(l => l.Id == "H1-04" || l.Id == "H1-05"));
            Assert.IsFalse(Line(lines, "P2-03").LocksControls);
            Assert.AreEqual(DialogueMode.Call, Line(lines, "P2-03").Mode);
            Assert.AreEqual(DialogueSpeakerId.Elder, Line(lines, "P2-03").Speaker);
        }

        [Test]
        public void ReadRows_QuotedCellsWithCommasQuotesAndLineBreaks()
        {
            const string csv = "﻿a,b,c\r\n1,\"x, y\",\"say \"\"hi\"\"\"\r\n2,\"two\r\nlines\",\r\n\r\n";
            var errors = new List<string>();
            List<DialogueCsvRow> rows = DialogueCsv.ReadRows(csv, errors);
            CollectionAssert.IsEmpty(errors);
            Assert.AreEqual(3, rows.Count);
            CollectionAssert.AreEqual(new[] { "a", "b", "c" }, rows[0].Cells);
            CollectionAssert.AreEqual(new[] { "1", "x, y", "say \"hi\"" }, rows[1].Cells);
            CollectionAssert.AreEqual(new[] { "2", "two\nlines", "" }, rows[2].Cells);
            Assert.AreEqual(3, rows[2].Line);
        }

        [Test]
        public void ReadRows_UnclosedQuote_Reported()
        {
            var errors = new List<string>();
            DialogueCsv.ReadRows("a,b\n1,\"open\n", errors);
            Assert.AreEqual(1, errors.Count);
            StringAssert.Contains("line 2", errors[0]);
        }

        [Test]
        public void ParseLines_BadRows_ReportedWithLineNumbers()
        {
            const string csv = "id,speaker,mode,text,lock,hint,choices\n" +
                               "A-01,ELDER,TALK,Hi,no,,\n" +
                               "A-01,ELDER,TALK,Again,no,,\n" +
                               "A-02,NOBODY,TALK,Hi,no,,\n" +
                               "A-03,MASTER,SHOUT,Hi,no,,\n" +
                               "A-04,MASTER,TALK,Hi,maybe,,\n" +
                               "A-05,MASTER,TALK,Hi,no,Parry:hit2,\n" +
                               "A-06,MASTER,CHOICE,Pick?,yes,,Only one\n" +
                               "A-07,MASTER,TALK,Hi,no,,Yes|No\n";
            var errors = new List<string>();
            List<DialogueLine> lines = DialogueCsv.ParseLines(csv, errors);
            Assert.AreEqual(1, lines.Count);
            Assert.AreEqual(7, errors.Count, string.Join("\n", errors));
            StringAssert.StartsWith("line 3:", errors[0]);
            StringAssert.StartsWith("line 9", errors[6]);
        }

        [Test]
        public void ParseLines_MissingColumn_Reported()
        {
            var errors = new List<string>();
            DialogueCsv.ParseLines("id,speaker,mode,text\nA,ELDER,TALK,Hi\n", errors);
            Assert.AreEqual(1, errors.Count);
            StringAssert.Contains("'lock'", errors[0]);
        }

        [TestCase("Parry:hits2", HintAction.Parry, HintCondition.Hits, 2)]
        [TestCase("Jump:idle20", HintAction.Jump, HintCondition.Idle, 20)]
        [TestCase("tea:WAIT3", HintAction.Tea, HintCondition.Wait, 3)]
        public void HintTryParse_Valid(string cell, HintAction action, HintCondition condition, int amount)
        {
            Assert.IsTrue(DialogueHint.TryParse(cell, out DialogueHint h));
            Assert.AreEqual(new DialogueHint(action, condition, amount), h);
        }

        [TestCase("Parry")]
        [TestCase("Parry:hits")]
        [TestCase("Parry:hits0")]
        [TestCase("Kick:hits2")]
        [TestCase("3:hits2")]
        [TestCase("Parry:soon2")]
        [TestCase("Parry:hits2:x")]
        public void HintTryParse_Invalid(string cell)
        {
            Assert.IsFalse(DialogueHint.TryParse(cell, out _));
        }

        [Test]
        public void HintTryParse_Empty_IsNoHint()
        {
            Assert.IsTrue(DialogueHint.TryParse("  ", out DialogueHint h));
            Assert.IsFalse(h.HasHint);
        }
    }
}
