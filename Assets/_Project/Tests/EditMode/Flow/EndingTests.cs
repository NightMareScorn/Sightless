using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Sightless.UI;
using Sightless.UI.Menu;
using UnityEngine;
using UnityEngine.UI;

namespace Sightless.Tests.Flow
{
    /// <summary>DEV-17: the ending, and the credits it shares with the main menu.</summary>
    public sealed class EndingTests
    {
        private const float STEP = 0.05f;
        private const string CREDITS = "# Game\r\nSomeone\r\n\r\n# Art\r\n#hash is not a heading\r\nThank you for playing.\r\n\r\n";

        private GameObject _go;
        private EndingScreen _ending;
        private List<string> _loaded;

        [SetUp]
        public void SetUp()
        {
            _loaded = new List<string>();
            _go = new GameObject("ending");
            _ending = _go.AddComponent<EndingScreen>();
            _ending.LoadScene = _loaded.Add;
            _ending.Open();
        }

        [TearDown]
        public void TearDown()
        {
            // OnDestroy does not run in EditMode: an open host would keep listening to the keys of later tests.
            foreach (MenuHost host in _go.GetComponentsInChildren<MenuHost>()) host.CloseAll();
            Object.DestroyImmediate(_go);
        }

        private static EndingTimeline Timeline() => new EndingTimeline(new[] { 1f, 3.5f, 6f }, 0.6f, 12f, 13f, 1f);

        // ---------- timeline ----------

        [TestCase(0.9f, 0)]
        [TestCase(1f, 1)]
        [TestCase(3.4f, 1)]
        [TestCase(3.5f, 2)]
        [TestCase(6f, 3)]
        [TestCase(12.9f, 3)]
        public void Timeline_ShowsTheLinesAtTheirTimes(float at, int shown)
        {
            EndingTimeline t = Timeline();
            t.Advance(at);
            Assert.AreEqual(shown, t.ShownLines);
            Assert.IsFalse(t.IsOver);
        }

        [Test]
        public void Timeline_FadesEachLineIn_EverythingOut_ThenIsOver()
        {
            EndingTimeline t = Timeline();
            t.Advance(1.3f);
            Assert.AreEqual(0.5f, t.LineAlpha(0), 1e-3f);
            Assert.AreEqual(0f, t.LineAlpha(1));
            t.Advance(10.7f);
            Assert.AreEqual(1f, t.LineAlpha(2));
            Assert.AreEqual(0f, t.Darkness, 1e-3f);
            t.Advance(0.5f);
            Assert.AreEqual(0.5f, t.Darkness, 1e-3f);
            t.Advance(0.5f);
            Assert.IsTrue(t.IsOver);
        }

        [Test]
        public void Timeline_Next_IsIgnoredForTheFirstSecond_ThenShowsLineAfterLine_ThenIsOver()
        {
            EndingTimeline t = Timeline();
            t.Advance(0.9f);
            t.Next();
            Assert.AreEqual(0, t.ShownLines);

            t.Advance(0.2f);
            t.Next();
            Assert.AreEqual(2, t.ShownLines);
            Assert.AreEqual(1f, t.LineAlpha(0), "the line before is fully there");
            t.Advance(2.4f);
            Assert.AreEqual(2, t.ShownLines, "the third keeps its 2.5 s after the second");
            t.Next();
            Assert.AreEqual(3, t.ShownLines);
            Assert.IsFalse(t.IsOver);
            t.Next();
            Assert.IsTrue(t.IsOver);
        }

        // ---------- screen ----------

        private void Run(float seconds)
        {
            for (float t = 0f; t < seconds - 1e-4f; t += STEP) _ending.Host.Current?.Tick(STEP);
        }

        [Test]
        public void Screen_HasTheThreeLines_TheFluteComesWithTheThird()
        {
            CollectionAssert.AreEqual(new[]
            {
                "The Gatekeeper has fallen.", "One student still listens.", "Far away, the flute plays again.",
            }, _ending.Lines);
            Run(5.9f);
            Assert.AreEqual(2, _ending.Timeline.ShownLines);
            Assert.IsFalse(_ending.FluteStarted);
            Run(0.2f);
            Assert.AreEqual(3, _ending.Timeline.ShownLines);
            Assert.IsTrue(_ending.FluteStarted);
        }

        [Test]
        public void Screen_OpensTheCreditsByItself_AndClosingThemLoadsTheMenuOnce()
        {
            Run(12.9f);
            Assert.AreSame(_ending, _ending.Host.Current);
            Run(0.2f);
            Assert.IsInstanceOf<CreditsPage>(_ending.Host.Current);
            Assert.AreEqual(1, _ending.Host.Depth, "the lines do not come back");
            Assert.IsEmpty(_loaded);

            _ending.Host.OnBack();

            Assert.IsFalse(_ending.Host.IsOpen);
            CollectionAssert.AreEqual(new[] { "MainMenu" }, _loaded);
        }

        [Test]
        public void Screen_Confirm_SkipsThroughTheLines_IntoTheCredits_WithTheFlute()
        {
            Run(1.1f);
            _ending.Host.Current.Confirm();
            Assert.IsFalse(_ending.FluteStarted);
            _ending.Host.Current.Confirm();
            Assert.IsTrue(_ending.FluteStarted);
            Assert.AreSame(_ending, _ending.Host.Current);
            _ending.Host.Current.Confirm();
            Assert.IsInstanceOf<CreditsPage>(_ending.Host.Current);
        }

        // ---------- credits ----------

        [Test]
        public void Credits_Parse_HeadingsGapsAndPlainLines()
        {
            List<CreditsLine> lines = CreditsRoll.Parse(CREDITS);

            CollectionAssert.AreEqual(new[] { "Game", "Someone", "", "Art", "#hash is not a heading", "Thank you for playing." },
                lines.Select(l => l.Text));
            CollectionAssert.AreEqual(new[] { true, false, false, true, false, false }, lines.Select(l => l.IsHeading));
        }

        [Test]
        public void Credits_ScrollUpFromUnderTheScreen_AndEndTwoSecondsAfterTheLastLineIsInTheMiddle()
        {
            var roll = new CreditsRoll(CREDITS);
            int last = roll.Lines.Count - 1;
            Assert.Less(roll.LineY(0), -180f);
            float y = roll.LineY(0);
            roll.Advance(1f);
            Assert.AreEqual(24f, roll.LineY(0) - y, 1e-3f);

            roll.Advance(roll.LastLineSeconds - 1f);
            Assert.AreEqual(0f, roll.LineY(last), 1e-2f);
            roll.Advance(1.9f);
            Assert.IsFalse(roll.IsDone);
            roll.Advance(0.2f);
            Assert.IsTrue(roll.IsDone);
        }

        private MenuHost OpenCredits(out CreditsPage page)
        {
            MenuHost host = MenuHost.Create(_go.transform);
            page = new CreditsPage(new TextAsset(CREDITS));
            host.Open(page);
            return host;
        }

        [Test]
        public void CreditsPage_DrawsHeadingsInGold_AndClosesByItself()
        {
            MenuHost host = OpenCredits(out CreditsPage page);
            Text[] rows = host.GetComponentsInChildren<Text>().Where(t => t.name.StartsWith("Credit ")).ToArray();
            Assert.AreEqual(6, rows.Length);
            Assert.AreEqual((Color)HudPalette.Gold, rows[0].color);
            Assert.AreEqual((Color)HudPalette.White, rows[1].color);

            page.Tick(page.Roll.TotalSeconds - 0.1f);
            Assert.IsTrue(host.IsOpen);
            page.Tick(0.2f);
            Assert.IsFalse(host.IsOpen);
        }

        [Test]
        public void CreditsPage_ClosesOnConfirm_AndOnEsc()
        {
            MenuHost host = OpenCredits(out CreditsPage page);
            page.Confirm();
            Assert.IsFalse(host.IsOpen);
            host = OpenCredits(out page);
            host.OnBack();
            Assert.IsFalse(host.IsOpen);
        }
    }
}
