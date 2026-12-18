using System.Collections.Generic;
using NUnit.Framework;
using Sightless.Settings;
using Sightless.UI.Menu;
using UnityEngine;

namespace Sightless.Tests.UI
{
    /// <summary>DEV-11 section 2: the Settings page and the menu host, without drawing.</summary>
    public sealed class MenuTests
    {
        private GameSettings _settings;
        private SettingsPageModel _page;

        [SetUp]
        public void SetUp()
        {
            _settings = new GameSettings(new MemorySettingsStorage());
            _page = new SettingsPageModel(_settings);
        }

        private void Select(SettingsRow row)
        {
            for (int i = 0; i < _page.Count && _page.SelectedRow != row; i++) _page.Move(1);
            Assert.AreEqual(row, _page.SelectedRow);
        }

        [Test]
        public void Page_HasTheTenRowsOfTheSpec_InOrder()
        {
            Assert.AreEqual(10, _page.Count);
            string[] labels = new string[10];
            for (int i = 0; i < 10; i++) labels[i] = _page.Label(_page.RowAt(i));
            Assert.AreEqual(new[]
            {
                "Master volume", "Music volume", "Ambience volume", "Text sounds volume", "Combat volume",
                "Screen shake", "Text speed", "Swap left/right channels", "Calibrate", "Back",
            }, labels);
        }

        [Test]
        public void Move_WrapsAtBothEnds()
        {
            _page.Move(-1);
            Assert.AreEqual(SettingsRow.Back, _page.SelectedRow);
            _page.Move(1);
            Assert.AreEqual(SettingsRow.Master, _page.SelectedRow);
        }

        [Test]
        public void Volume_StepsByTenPercent_AndIsSavedAtOnce()
        {
            Select(SettingsRow.Combat);
            _page.Change(-1);
            _page.Change(-1);
            Assert.AreEqual(80, _settings.Volume(VolumeGroup.Combat));
            Assert.AreEqual(100, _settings.Volume(VolumeGroup.Master), "only the selected bar moves");
            _page.Change(1);
            _page.Change(1);
            Assert.AreEqual(100, _settings.Volume(VolumeGroup.Combat), "stops at 100");
            for (int i = 0; i < 15; i++) _page.Change(-1);
            Assert.AreEqual(0, _settings.Volume(VolumeGroup.Combat), "stops at 0");
        }

        [Test]
        public void Shake_And_TextSpeed_StepThroughTheirChoices()
        {
            Select(SettingsRow.Shake);
            _page.Change(-1);
            Assert.AreEqual(50, _settings.ShakePercent);
            _page.Change(-1);
            Assert.AreEqual(0, _settings.ShakePercent);
            Assert.AreEqual("0%", _page.Value(SettingsRow.Shake));
            Select(SettingsRow.TextSpeed);
            _page.Change(1);
            Assert.AreEqual(TextSpeed.Fast, _settings.TextSpeed);
            _page.Change(-1);
            _page.Change(-1);
            Assert.AreEqual(TextSpeed.Slow, _settings.TextSpeed);
        }

        [Test]
        public void Swap_FlipsWithAD_AndWithConfirm()
        {
            Select(SettingsRow.Swap);
            Assert.AreEqual("Off", _page.Value(SettingsRow.Swap));
            _page.Change(1);
            Assert.IsTrue(_settings.SwapChannels);
            Assert.AreEqual(SettingsAction.None, _page.Confirm());
            Assert.IsFalse(_settings.SwapChannels);
        }

        [Test]
        public void Confirm_OnCalibrateAndBack_AskForThem_OnOtherRowsNothing()
        {
            Select(SettingsRow.Calibrate);
            Assert.AreEqual(SettingsAction.OpenCalibration, _page.Confirm());
            Select(SettingsRow.Back);
            Assert.AreEqual(SettingsAction.Back, _page.Confirm());
            Select(SettingsRow.Master);
            Assert.AreEqual(SettingsAction.None, _page.Confirm());
        }

        [Test]
        public void Calibrate_ShowsTheStoredDelay()
        {
            _settings.SetAudioOffset(84);
            Assert.AreEqual("Delay 84 ms", _page.Value(SettingsRow.Calibrate));
        }

        [TestCase(100, "[##########] 100%")]
        [TestCase(70, "[#######---] 70%")]
        [TestCase(0, "[----------] 0%")]
        public void Bar_ShowsTenCells(int percent, string expected) => Assert.AreEqual(expected, SettingsPageModel.Bar(percent));

        [Test]
        public void Lines_MarkOnlyTheSelectedRow()
        {
            _page.Move(1);
            List<MenuLine> lines = _page.Lines();
            Assert.AreEqual(10, lines.Count);
            for (int i = 0; i < lines.Count; i++) Assert.AreEqual(i == 1, lines[i].Selected);
            Assert.IsNull(lines[9].Value, "Back has no value");
        }

        private sealed class FakePage : IMenuPage
        {
            public readonly List<string> Log = new List<string>();
            public void Enter(MenuHost host) => Log.Add("enter");
            public void Move(int x, int y) => Log.Add($"move {x},{y}");
            public void Confirm() => Log.Add("confirm");
            public void Back() => Log.Add("back");
            public void Tick(float dt) { }
            public void Exit() => Log.Add("exit");
        }

        [Test]
        public void Host_StacksPages_PopsBackToTheOneBelow_AndClosesWhenNoneIsLeft()
        {
            var go = new GameObject("host");
            try
            {
                var host = go.AddComponent<MenuHost>();
                var root = new FakePage();
                var over = new FakePage();
                int closed = 0;
                host.Closed += () => closed++;

                host.Open(root);
                Assert.AreEqual(1, host.Depth);
                host.Push(over);
                Assert.AreEqual(2, host.Depth);
                CollectionAssert.AreEqual(new[] { "enter", "exit" }, root.Log);

                host.OnBack();
                Assert.AreEqual(Time.frameCount, host.LastBackFrame, "a Back from a second page is remembered for the pause toggle");
                host.Pop();
                Assert.AreEqual(1, host.Depth);
                Assert.AreSame(root, host.Current);
                CollectionAssert.AreEqual(new[] { "enter", "exit", "enter" }, root.Log);

                host.Pop();
                Assert.IsFalse(host.IsOpen);
                Assert.AreEqual(1, closed);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Host_BackOnTheFirstPage_IsLeftToThePage_AndNotRemembered()
        {
            var go = new GameObject("host");
            try
            {
                var host = go.AddComponent<MenuHost>();
                var root = new FakePage();
                host.Open(root);
                host.OnBack();
                Assert.AreEqual(-1, host.LastBackFrame, "Esc on the first page resumes");
                CollectionAssert.Contains(root.Log, "back");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Screen_DrawsTitleLinesAndHint_InThePaletteOnAPixelCanvas()
        {
            MenuScreen screen = MenuScreen.Create();
            try
            {
                Assert.IsFalse(screen.IsVisible);
                screen.Show("Settings", null, _page.Lines(), "W/S choose");
                Assert.IsTrue(screen.IsVisible);
                Assert.IsNotNull(screen.GetComponent<Canvas>());
                Assert.AreEqual(RenderMode.ScreenSpaceOverlay, screen.GetComponent<Canvas>().renderMode);
                Assert.IsNotNull(screen.GetComponent<Sightless.UI.PixelCanvasScaler>());

                var texts = screen.GetComponentsInChildren<UnityEngine.UI.Text>(true);
                UnityEngine.UI.Text Find(string name) => System.Array.Find(texts, t => t.name == name);
                Assert.AreEqual("Settings", Find("Title").text);
                Assert.AreEqual("W/S choose", Find("Hint").text);
                Assert.AreEqual("> Master volume", Find("Line 0").text);
                Assert.AreEqual((Color)Sightless.UI.HudPalette.Gold, Find("Line 0").color, "the cursor line is gold");
                Assert.AreEqual("  Music volume", Find("Line 1").text);
                Assert.AreEqual((Color)Sightless.UI.HudPalette.White, Find("Line 1").color);
                Assert.AreEqual("[##########] 100%", Find("Value 0").text);
                Assert.IsTrue(Find("Line 9").enabled);

                screen.Show("Paused", null, new[] { new MenuLine("Resume", null, true) }, null);
                Assert.IsFalse(Find("Line 1").enabled, "lines beyond the page are hidden");
                Assert.AreEqual("> Resume", Find("Line 0").text, "a centred line carries no indent when not selected");
                screen.Hide();
                Assert.IsFalse(screen.IsVisible);
            }
            finally { Object.DestroyImmediate(screen.gameObject); }
        }
    }
}
