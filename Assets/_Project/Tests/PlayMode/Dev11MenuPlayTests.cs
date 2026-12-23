using System.Collections;
using System.Reflection;
using NUnit.Framework;
using Sightless.Calibration;
using Sightless.Core.Timing;
using Sightless.Dialogue;
using Sightless.Enemies;
using Sightless.Input;
using Sightless.Player;
using Sightless.Settings;
using Sightless.UI;
using System.Linq;
using Sightless.UI.Menu;
using Sightless.World;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Sightless.Tests.PlayMode
{
    /// <summary>
    /// DEV-11 smoke run in Play mode on the built scenes (explicit: needs the Editor's audio, so CI does not run it). Any error or
    /// exception logged fails it. Uses in-memory settings, so the developer's own saved settings stay untouched. Run:
    /// <c>-runTests -testPlatform PlayMode -testFilter Sightless.Tests.PlayMode.Dev11MenuPlayTests</c>.
    /// </summary>
    public class Dev11MenuPlayTests
    {
        private GameSettings _settings;

        [SetUp]
        public void SetUp()
        {
            _settings = new GameSettings(new MemorySettingsStorage());
            GameSettings.SetShared(_settings);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            GamePause.Reset();
            GameSettings.SetShared(null);
        }

        [UnityTest, Explicit("Play-mode smoke run: run it by name.")]
        public IEnumerator PauseMenu_FreezesTheGame_NavigatesAndResumes([ValueSource(nameof(Scenes))] string scene)
        {
            yield return SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
            yield return new WaitForSeconds(1f);
            var reader = Object.FindAnyObjectByType<InputReader>();
            Assert.IsNotNull(reader, "InputReader");
            var cursor = reader.GetComponent<GameplayCursorLock>();
            var menu = reader.GetComponent<PauseMenu>();
            var controller = reader.GetComponent<PauseController>();
            Assert.IsNotNull(cursor);
            Assert.IsNotNull(menu, "PauseMenu is added next to the cursor lock");
            Assert.IsNotNull(controller);
            DspGameClock clock = reader.Clock;
            Assert.AreEqual(1f, Time.timeScale);

            // Pause: frozen, menu up.
            cursor.PressPauseToggle();
            yield return null;
            Assert.IsTrue(cursor.Paused, "Esc pauses (the Disciple is alive and nothing fades)");
            Assert.AreEqual(0f, Time.timeScale);
            Assert.IsTrue(GamePause.IsPaused);
            Assert.IsFalse(AudioListener.pause, "the listener stays on: pausing it stops the dsp clock");
            Assert.IsTrue(menu.IsOpen);
            Assert.IsTrue(menu.Host.Screen.IsVisible);
            Assert.AreEqual(0, reader.Move.sqrMagnitude, "no input reaches the game while paused");

            double frozen = clock.Now;
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.AreEqual(frozen, clock.Now, 1e-6, "the game clock stands still while paused");
            Assert.IsTrue(cursor.IsPauseBlocked == false, "root page: Esc may resume");

            // Settings page: move through every row, change values, go back.
            IMenuPage root = menu.Host.Current;
            root.Move(0, 1);
            root.Confirm();
            yield return null;
            Assert.AreEqual(2, menu.Host.Depth);
            Assert.IsTrue(cursor.IsPauseBlocked, "Esc on a sub-page goes back, it does not resume");
            IMenuPage settings = menu.Host.Current;
            for (int i = 0; i < 10; i++)
            {
                settings.Move(-1, 0);
                settings.Move(0, 1);
                yield return null;
            }
            menu.Host.OnBack();
            cursor.PressPauseToggle(); // the Esc of that same frame must not also resume
            Assert.AreEqual(1, menu.Host.Depth);
            Assert.IsTrue(cursor.Paused, "going back did not resume");
            yield return null;

            // Calibration from the menu, then skip.
            menu.Host.Current.Move(0, 1);
            menu.Host.Current.Confirm(); // Calibrate (row 2)
            yield return null;
            Assert.AreEqual(2, menu.Host.Depth);
            Assert.IsInstanceOf<CalibrationPage>(menu.Host.Current);
            for (int i = 0; i < 10; i++) yield return null;
            menu.Host.OnBack(); // Esc = Skip
            yield return null;
            Assert.AreEqual(1, menu.Host.Depth);
            Assert.IsTrue(_settings.Calibrated);
            Assert.AreEqual(0, _settings.AudioOffsetMs);

            // Resume.
            yield return null; // leave the frame of the last Back
            menu.Host.Current.Move(0, -1);
            menu.Host.Current.Move(0, -1);
            menu.Host.Current.Confirm(); // Resume
            yield return null;
            Assert.IsFalse(cursor.Paused);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsFalse(GamePause.IsPaused);
            Assert.IsFalse(AudioListener.pause);
            Assert.IsFalse(menu.IsOpen);
            double after = clock.Now;
            yield return new WaitForSeconds(0.3f);
            Assert.Greater(clock.Now, after, "the game clock runs again");
            Assert.Less(clock.Now - frozen, 3.0, "and carries on from where it stopped: the 0.5 s menu time was not added");
        }

        public static string[] Scenes => new[] { "Prologue", "Area1" };

        [UnityTest, Explicit("Play-mode smoke run: run it by name.")]
        public IEnumerator FirstLaunch_BeginShowsTheCalibration_ThenLoadsThePrologue()
        {
            yield return SceneManager.LoadSceneAsync("Bootstrap", LoadSceneMode.Single);
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual("MainMenu", SceneManager.GetActiveScene().name);
            var host = Object.FindAnyObjectByType<MenuHost>();
            Assert.IsInstanceOf<MainMenuScreen>(host.Current);
            host.Current.Confirm(); // Begin
            Assert.IsInstanceOf<CalibrationPage>(host.Current, "an uncalibrated game shows the calibration");
            var flow = ((CalibrationPage)host.Current).Flow;
            yield return WaitFor(() => flow.State == CalibrationState.BellWait, 4f);
            Assert.AreEqual(CalibrationState.BellWait, flow.State, "the first bell sounds on the first launch too");

            host.OnBack(); // Esc = Skip
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual("Prologue", SceneManager.GetActiveScene().name);
            Assert.IsTrue(_settings.Calibrated);
        }

        [UnityTest, Explicit("Play-mode smoke run: run it by name.")]
        public IEnumerator WholeLoop_MenuPrologueQuit_BossDeathEndingCreditsMenu_BeginAgain()
        {
            _settings.MarkCalibrated();
            yield return SceneManager.LoadSceneAsync("Bootstrap", LoadSceneMode.Single);
            yield return WaitForScene("MainMenu", 5f);
            yield return Begin();

            // Quit to menu from the pause.
            yield return new WaitForSeconds(1f);
            var reader = Object.FindAnyObjectByType<InputReader>();
            reader.GetComponent<GameplayCursorLock>().PressPauseToggle();
            yield return null;
            MenuHost pause = reader.GetComponent<PauseMenu>().Host;
            pause.Current.Move(0, -1);
            pause.Current.Confirm();
            pause.Current.Move(0, -1);
            pause.Current.Confirm(); // Yes
            yield return WaitForScene("MainMenu", 5f);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsFalse(GamePause.IsPaused);

            // The boss dies: what F10 -> 3, E, F10 -> 5 and a Strike do.
            yield return SceneManager.LoadSceneAsync("Area1", LoadSceneMode.Single);
            yield return new WaitForSeconds(1f);
            var encounter = Object.FindAnyObjectByType<GatekeeperEncounter>();
            var playtest = Object.FindAnyObjectByType<Area1PlaytestMenu>();
            playtest.ToggleGodMode();
            bool sent = false;
            var dialogue = Object.FindAnyObjectByType<DialogueRunner>();
            yield return WaitFor(() =>
            {
                if (dialogue.CapturesInteract) dialogue.PressAdvance(dialogue.Now); // the opening lines
                return sent = playtest.TeleportToGatekeeper();
            }, 20f);
            Assert.IsTrue(sent);
            yield return new WaitForSeconds(2f);
            Object.FindAnyObjectByType<PlayerMotor>().Teleport((Vector2)encounter.transform.position + new Vector2(0f, 0.01f));
            yield return WaitFor(() => encounter.Enter(GamePause.UnscaledNow), 3f);
            yield return WaitFor(() => encounter.Timeline.Stage == EncounterStage.Fighting, 5f);
            Assert.AreEqual(EncounterStage.Fighting, encounter.Timeline.Stage);
            Assert.IsTrue(playtest.SetBossHealthToOne());
            var boss = Object.FindAnyObjectByType<Gatekeeper>();
            typeof(Gatekeeper).GetMethod("TakeDirectDamage", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(boss, new object[] { 1 });
            Assert.IsFalse(boss.IsAlive);
            yield return WaitForScene("Ending", 6f);

            // The lines, the credits, the menu.
            var ending = Object.FindAnyObjectByType<EndingScreen>();
            yield return WaitFor(() => ending.Host != null && ending.Timeline.ShownLines == 1, 3f);
            ending.Host.Current.Confirm();
            ending.Host.Current.Confirm();
            Assert.IsTrue(ending.FluteStarted);
            yield return WaitFor(() => ending.GetComponent<AudioSource>().isPlaying, 1f);
            Assert.IsTrue(ending.GetComponent<AudioSource>().isPlaying);
            ending.Host.Current.Confirm();
            Assert.IsInstanceOf<CreditsPage>(ending.Host.Current);
            yield return new WaitForSeconds(0.5f);
            ending.Host.Current.Confirm();
            yield return WaitForScene("MainMenu", 5f);

            yield return Begin();
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsFalse(GamePause.IsPaused);
        }

        private static IEnumerator Begin()
        {
            yield return null;
            var menu = Object.FindAnyObjectByType<MainMenuScreen>();
            menu.Host.Current.Confirm();
            menu.Host.Current.Confirm();
            yield return WaitForScene("Prologue", 5f);
        }

        private static IEnumerator WaitForScene(string scene, float seconds)
        {
            yield return WaitFor(() => SceneManager.GetActiveScene().name == scene, seconds);
            Assert.AreEqual(scene, SceneManager.GetActiveScene().name);
        }

        private static AudioSource Source(MenuHost host, string name) =>
            System.Array.Find(host.GetComponentsInChildren<AudioSource>(true), a => a.name == name);

        private static IEnumerator WaitFor(System.Func<bool> condition, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
        }

        /// <summary>The whole calibration from the pause menu: bells heard, answers, ticks heard, presses counted, Accept saves.</summary>
        [UnityTest, Explicit("Play-mode smoke run: run it by name.")]
        public IEnumerator Calibration_FromThePauseMenu_RunsEndToEnd([ValueSource(nameof(EntryPoints))] string entry)
        {
            yield return SceneManager.LoadSceneAsync("Prologue", LoadSceneMode.Single);
            yield return new WaitForSeconds(1f);
            var reader = Object.FindAnyObjectByType<InputReader>();
            var cursor = reader.GetComponent<GameplayCursorLock>();
            var menu = reader.GetComponent<PauseMenu>();
            cursor.PressPauseToggle();
            yield return null;
            Assert.IsTrue(cursor.Paused);

            if (entry == "settings")
            {
                menu.Host.Current.Move(0, 1);
                menu.Host.Current.Confirm(); // Settings
                yield return null;
                IMenuPage page = menu.Host.Current;
                for (int i = 0; i < 8; i++) page.Move(0, 1); // down to the Calibrate row
                page.Confirm();
            }
            else
            {
                menu.Host.Current.Move(0, 1);
                menu.Host.Current.Move(0, 1);
                menu.Host.Current.Confirm(); // Calibrate
            }
            yield return null;
            var calibration = menu.Host.Current as CalibrationPage;
            Assert.IsNotNull(calibration, "the calibration page opened");
            CalibrationFlow flow = calibration.Flow;
            StringAssert.Contains("Put on your headphones", flow.Body);
            double d0 = AudioSettings.dspTime;
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.Greater(AudioSettings.dspTime - d0, 0.3, "the dsp clock runs in a paused game");
            AudioSource bell = Source(menu.Host, "Calibration bell");
            Assert.IsNotNull(bell);

            // Step 1: the first bell must sound within a few real seconds although the game is paused.
            yield return WaitFor(() => flow.State == CalibrationState.BellWait, 4f);
            Assert.AreEqual(CalibrationState.BellWait, flow.State, "the first bell came (the flow's timer advances while paused)");
            yield return null;
            Assert.IsTrue(bell.isPlaying, "the bell is heard in a paused game");
            Assert.IsTrue(bell.ignoreListenerPause);
            for (int i = 0; i < 4; i++)
            {
                yield return WaitFor(() => flow.State == CalibrationState.BellWait, 4f);
                Assert.AreEqual(CalibrationState.BellWait, flow.State, "bell " + i);
                calibration.Move(flow.Bells[i] == BellSide.Left ? -1 : 1, 0); // A / D
                yield return null;
            }

            // Step 2: ticks heard, presses counted.
            yield return WaitFor(() => flow.State == CalibrationState.LatencyRunning, 6f);
            Assert.AreEqual(CalibrationState.LatencyRunning, flow.State);
            var ticks = new System.Collections.Generic.List<double>(flow.MeasuredTicks);
            int heard = 0;
            int pressed = 0;
            var tickSources = System.Linq.Enumerable.Range(0, 4).Select(i => Source(menu.Host, "Calibration tick " + i)).ToArray();
            var reader2 = reader.Clock;
            float end = Time.realtimeSinceStartup + 12f;
            while (flow.State == CalibrationState.LatencyRunning && Time.realtimeSinceStartup < end)
            {
                if (tickSources.Any(t => t.isPlaying)) heard++;
                if (pressed < ticks.Count && reader2.RawNow >= ticks[pressed] + 0.05)
                {
                    flow.ActionPressed(ticks[pressed] + 0.05);
                    pressed++;
                }
                yield return null;
            }
            Assert.Greater(heard, 0, "the ticks are heard");
            Assert.AreEqual(8, pressed, "the run reached every measured tick in real time");
            Assert.AreEqual(CalibrationState.LatencyResult, flow.State);
            StringAssert.Contains("Your delay: 50 ms", flow.Body);

            calibration.Confirm(); // Accept
            Assert.AreEqual(50, _settings.AudioOffsetMs);
            yield return WaitFor(() => menu.Host.Depth == (entry == "settings" ? 2 : 1), 4f);
            Assert.AreEqual(entry == "settings" ? 2 : 1, menu.Host.Depth, "back to the menu it came from");
            if (entry == "settings")
            {
                var settings = (SettingsPage)menu.Host.Current;
                Assert.AreEqual("Delay 50 ms", settings.Model.Value(SettingsRow.Calibrate));
            }
        }

        public static string[] EntryPoints => new[] { "pause", "settings" };
    }
}
