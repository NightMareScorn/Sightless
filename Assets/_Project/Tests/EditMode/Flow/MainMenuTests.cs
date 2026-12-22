using System.Collections.Generic;
using NUnit.Framework;
using Sightless.Calibration;
using Sightless.Core.Timing;
using Sightless.Settings;
using Sightless.UI;
using Sightless.UI.Menu;
using UnityEngine;
using UnityEngine.UI;

namespace Sightless.Tests.Flow
{
    /// <summary>DEV-17: the main menu and what Begin does.</summary>
    public sealed class MainMenuTests
    {
        private const int BEGIN = 0, SETTINGS = 1, CREDITS = 2, QUIT = 3;
        private const float FADE_SECONDS = 0.5f;

        private GameObject _go;
        private MainMenuScreen _menu;
        private GameSettings _settings;
        private List<string> _loaded;
        private int _quits;

        [SetUp]
        public void SetUp()
        {
            _settings = new GameSettings(new MemorySettingsStorage());
            _loaded = new List<string>();
            _quits = 0;
            _go = new GameObject("menu");
            _menu = _go.AddComponent<MainMenuScreen>();
            _menu.LoadScene = _loaded.Add;
            _menu.QuitGame = () => _quits++;
            _menu.Open(_settings, _go.AddComponent<DspGameClock>());
        }

        [TearDown]
        public void TearDown()
        {
            // OnDestroy does not run in EditMode: an open host would keep listening to the keys of later tests.
            _menu.Host.CloseAll();
            Object.DestroyImmediate(_go);
        }

        private void Choose(int row)
        {
            while (_menu.Selected != row) _menu.Move(0, 1);
            _menu.Confirm();
        }

        private Text Find(string name) => System.Array.Find(_go.GetComponentsInChildren<Text>(true), t => t.name == name);

        [Test]
        public void Page_HasTheTitleAndFourRows_AtTheirPlaces()
        {
            Assert.AreEqual("SIGHTLESS", Find("Title").text);
            Assert.AreEqual(40, Find("Title").fontSize);
            Assert.AreEqual((Color)HudPalette.Gold, Find("Title").color);
            Assert.AreEqual(80f, ((RectTransform)Find("Title").transform).anchoredPosition.y);
            string[] rows = { "> Begin", "Settings", "Credits", "Quit" };
            for (int i = 0; i < rows.Length; i++)
            {
                Assert.AreEqual(rows[i], Find($"Line {i}").text);
                Assert.AreEqual(-20f - 16f * i, ((RectTransform)Find($"Line {i}").transform).anchoredPosition.y);
            }
            Assert.AreEqual(0.55f, Find("Title").transform.parent.GetComponent<Image>().color.a, 1e-4f);
        }

        [Test]
        public void OtherPages_KeepTheSmallTitleAndTheDarkOverlay()
        {
            Choose(SETTINGS);

            Assert.IsInstanceOf<SettingsPage>(_menu.Host.Current);
            Assert.AreEqual(10, Find("Title").fontSize);
            Assert.AreEqual(140f, ((RectTransform)Find("Title").transform).anchoredPosition.y);
            Assert.AreEqual(0.9f, Find("Title").transform.parent.GetComponent<Image>().color.a, 1e-4f);
        }

        [Test]
        public void Begin_Calibrated_FadesForHalfASecond_ThenLoadsThePrologue()
        {
            _settings.MarkCalibrated();

            Choose(BEGIN);

            Assert.IsTrue(_menu.IsStarting);
            Assert.AreEqual(1, _menu.Host.Depth, "no calibration");
            _menu.Tick(FADE_SECONDS * 0.5f);
            Assert.AreEqual(0.5f, _menu.Darkness, 1e-4f);
            Assert.IsEmpty(_loaded);
            _menu.Tick(FADE_SECONDS * 0.5f + 0.01f);
            Assert.AreEqual(1f, _menu.Darkness);
            CollectionAssert.AreEqual(new[] { "Prologue" }, _loaded);
        }

        [Test]
        public void Begin_NotCalibrated_OpensTheCalibration_AndSkippingItStartsTheGame()
        {
            Choose(BEGIN);

            Assert.IsInstanceOf<CalibrationPage>(_menu.Host.Current);
            Assert.IsFalse(_menu.IsStarting);
            _menu.Host.OnBack(); // Esc = Skip
            Assert.AreEqual(1, _menu.Host.Depth);
            Assert.IsTrue(_settings.Calibrated);
            Assert.IsTrue(_menu.IsStarting);
            _menu.Tick(FADE_SECONDS + 0.01f);
            CollectionAssert.AreEqual(new[] { "Prologue" }, _loaded);
        }

        [Test]
        public void CalibrationFromSettings_GoesBackToSettings_AndNeverStartsTheGame()
        {
            Choose(SETTINGS);
            var settings = (SettingsPage)_menu.Host.Current;
            while (settings.Model.SelectedRow != SettingsRow.Calibrate) settings.Move(0, 1);
            settings.Confirm();
            Assert.IsInstanceOf<CalibrationPage>(_menu.Host.Current);

            _menu.Host.OnBack();

            Assert.AreSame(settings, _menu.Host.Current);
            _menu.Host.OnBack();
            _menu.Tick(FADE_SECONDS * 2f);
            Assert.IsFalse(_menu.IsStarting);
            Assert.IsEmpty(_loaded);
        }

        [Test]
        public void WhileStarting_NothingElseWorks_AndTheGameLoadsOnce()
        {
            _settings.MarkCalibrated();
            Choose(BEGIN);

            _menu.Confirm();
            _menu.Move(0, 1);
            Assert.AreEqual(BEGIN, _menu.Selected);
            Assert.IsFalse(_menu.PlaysMenuSounds);
            for (int i = 0; i < 5; i++)
            {
                _menu.Tick(FADE_SECONDS);
                _menu.Confirm();
            }

            Assert.AreEqual(1, _loaded.Count);
            Assert.AreEqual(1, _menu.Host.Depth);
        }

        [Test]
        public void Esc_DoesNothing_AndQuitQuits()
        {
            _menu.Host.OnBack();
            Assert.IsTrue(_menu.Host.IsOpen);
            Assert.AreEqual(0, _quits);

            Choose(QUIT);

            Assert.AreEqual(1, _quits);
        }

        [Test]
        public void Credits_OpenOverTheMenu_AndCloseBackToIt()
        {
            Choose(CREDITS);
            Assert.IsInstanceOf<CreditsPage>(_menu.Host.Current);
            Assert.IsFalse(_menu.Host.Screen.IsVisible);

            _menu.Host.OnBack();

            Assert.AreSame(_menu, _menu.Host.Current);
            Assert.IsTrue(_menu.Host.Screen.IsVisible);
            Assert.AreEqual(CREDITS, _menu.Selected);
        }
    }
}
