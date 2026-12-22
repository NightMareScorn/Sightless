using System.Collections.Generic;
using NUnit.Framework;
using Sightless.Core.Timing;
using Sightless.Input;
using Sightless.UI;
using Sightless.UI.Menu;
using UnityEngine;
using UnityEngine.UI;

namespace Sightless.Tests.Flow
{
    /// <summary>DEV-17: the "Quit to menu" row of the pause menu, its question, and leaving a paused game.</summary>
    public sealed class QuitToMenuTests
    {
        private GameObject _go;
        private PauseController _controller;
        private PauseMenu _menu;
        private List<string> _loaded;

        [SetUp]
        public void SetUp()
        {
            GamePause.Reset();
            _loaded = new List<string>();
            _go = new GameObject("player");
            _go.AddComponent<GameplayCursorLock>();
            _controller = _go.AddComponent<PauseController>();
            _menu = _go.AddComponent<PauseMenu>();
            _menu.LoadScene = _loaded.Add;
            _controller.Apply(true);
            _menu.Open();
        }

        [TearDown]
        public void TearDown()
        {
            // OnDestroy does not run in EditMode: an open host would keep listening to the keys of later tests.
            _menu.Host.CloseAll();
            Object.DestroyImmediate(_go);
            Time.timeScale = 1f;
            GamePause.Reset();
        }

        private PauseMenu.QuitPage OpenQuestion()
        {
            _menu.Host.Current.Move(0, -1); // up from Resume: the last row
            _menu.Host.Current.Confirm();
            return (PauseMenu.QuitPage)_menu.Host.Current;
        }

        private Text Find(string name) => System.Array.Find(_go.GetComponentsInChildren<Text>(true), t => t.name == name);

        [Test]
        public void PauseList_HasQuitToMenuAsItsFourthRow()
        {
            Assert.AreEqual("> Resume", Find("Line 0").text);
            Assert.AreEqual("Quit to menu", Find("Line 3").text);
        }

        [Test]
        public void Question_StartsOnNo_AndNoOrEscGoesBackToThePauseList()
        {
            PauseMenu.QuitPage page = OpenQuestion();
            Assert.IsFalse(page.IsYesSelected);
            Assert.AreEqual("Quit to menu?", Find("Title").text);
            Assert.AreEqual("Your progress will be lost.", Find("Body").text);
            Assert.AreEqual("Yes", Find("Line 0").text);
            Assert.AreEqual("> No", Find("Line 1").text);

            page.Confirm();
            Assert.IsInstanceOf<PauseMenu.RootPage>(_menu.Host.Current);
            _menu.Host.Current.Confirm(); // the cursor is still on Quit to menu
            _menu.Host.OnBack();
            Assert.IsInstanceOf<PauseMenu.RootPage>(_menu.Host.Current);

            Assert.IsEmpty(_loaded);
            Assert.IsTrue(GamePause.IsPaused);
        }

        [Test]
        public void Yes_LoadsTheMainMenuOnce_WithThePauseCleared_AndTheGameSoundsMuted()
        {
            var game = new GameObject("game sound").AddComponent<AudioSource>();
            var ui = new GameObject("menu sound").AddComponent<AudioSource>();
            ui.ignoreListenerPause = true;
            try
            {
                PauseMenu.QuitPage page = OpenQuestion();
                page.Move(0, -1);
                Assert.IsTrue(page.IsYesSelected);
                Assert.AreEqual(0f, Time.timeScale);

                page.Confirm();
                page.Confirm();
                page.Back();

                CollectionAssert.AreEqual(new[] { "MainMenu" }, _loaded);
                Assert.AreEqual(1f, Time.timeScale);
                Assert.IsFalse(GamePause.IsPaused);
                Assert.IsFalse(_controller.IsFrozen);
                Assert.IsTrue(game.mute, "a held cue that is scheduled again cannot be heard");
                Assert.IsFalse(ui.mute);
            }
            finally
            {
                Object.DestroyImmediate(game.gameObject);
                Object.DestroyImmediate(ui.gameObject);
            }
        }
    }
}
