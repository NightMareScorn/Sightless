using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Sightless.Calibration;
using Sightless.Settings;
using UnityEditor.SceneManagement;

namespace Sightless.Tests.Calibration
{
    /// <summary>DEV-11 section 4 / 5: the latency maths, the left/right test and the calibration state machine.</summary>
    public sealed class CalibrationTests
    {
        // ---------- latency maths ----------

        private static double[] Ticks(double first = 10.0) =>
            Enumerable.Range(0, 8).Select(i => first + i * 0.6).ToArray();

        [Test]
        public void Latency_MeanOfPressMinusTick_InMs()
        {
            double[] ticks = Ticks();
            double[] presses = ticks.Select(t => t + 0.080).ToArray();
            LatencyResult r = LatencyMath.Evaluate(ticks, presses);
            Assert.IsFalse(r.TooFew);
            Assert.AreEqual(8, r.ValidCount);
            Assert.AreEqual(80, r.OffsetMs);
        }

        [Test]
        public void Latency_MeanAcrossDifferentDelays()
        {
            double[] ticks = Ticks();
            double[] delays = { 0.060, 0.100, 0.080, 0.120, 0.040, 0.100, 0.080, 0.060 }; // mean 80 ms
            LatencyResult r = LatencyMath.Evaluate(ticks, ticks.Select((t, i) => t + delays[i]).ToArray());
            Assert.AreEqual(80, r.OffsetMs);
            Assert.AreEqual(80.0, r.MeanMs, 1e-6);
        }

        [Test]
        public void Latency_PressesFurtherThan300msFromTheNearestTick_AreNotCounted()
        {
            // The ticks are 600 ms apart, so only a press before the first tick or after the last can be that far from all of them.
            double[] ticks = Ticks();
            var presses = new List<double>();
            for (int i = 1; i < 6; i++) presses.Add(ticks[i] + 0.1);        // 5 inside the window
            presses.Add(ticks[0] - 0.301);                                   // just before the window of the first tick
            presses.Add(ticks[7] + 0.301);                                   // just after the window of the last tick
            LatencyResult r = LatencyMath.Evaluate(ticks, presses);
            Assert.AreEqual(5, r.ValidCount);
            Assert.IsTrue(r.TooFew, "fewer than 6 valid presses: try again");

            presses.Add(ticks[0] - 0.299); // inside now: the sixth
            Assert.AreEqual(6, LatencyMath.Evaluate(ticks, presses).ValidCount);
        }

        [Test]
        public void Latency_AtTheWindowEdge_Counts()
        {
            double[] ticks = Ticks();
            var presses = ticks.Skip(1).Take(5).Select(t => t + 0.05).ToList();
            presses.Add(ticks[0] - 0.3);
            LatencyResult r = LatencyMath.Evaluate(ticks, presses);
            Assert.AreEqual(6, r.ValidCount);
            Assert.IsFalse(r.TooFew);
        }

        [Test]
        public void Latency_SixValidIsEnough_FiveIsNot()
        {
            double[] ticks = Ticks();
            Assert.IsFalse(LatencyMath.Evaluate(ticks, ticks.Take(6).Select(t => t + 0.05).ToArray()).TooFew);
            Assert.IsTrue(LatencyMath.Evaluate(ticks, ticks.Take(5).Select(t => t + 0.05).ToArray()).TooFew);
            Assert.IsTrue(LatencyMath.Evaluate(ticks, new double[0]).TooFew);
        }

        [Test]
        public void Latency_ExtraPresses_AreIgnored_TheNearestPressPerTickCounts()
        {
            double[] ticks = Ticks();
            var presses = new List<double>();
            foreach (double t in ticks)
            {
                presses.Add(t + 0.200); // an early stray ... of the tick it is nearest to
                presses.Add(t + 0.060); // the real one: nearer
            }
            LatencyResult r = LatencyMath.Evaluate(ticks, presses);
            Assert.AreEqual(8, r.ValidCount, "one press per tick, never twice");
            Assert.AreEqual(60, r.OffsetMs, "the nearest press of each tick");
        }

        [Test]
        public void Latency_OnePressNeverCountsForTwoTicks()
        {
            double[] ticks = Ticks();
            // a single press between ticks 0 and 1, plus the other six exact
            var presses = ticks.Skip(2).Select(t => t + 0.05).ToList();
            presses.Add(ticks[0] + 0.3);
            LatencyResult r = LatencyMath.Evaluate(ticks, presses);
            Assert.AreEqual(7, r.ValidCount);
        }

        [Test]
        public void Latency_OffsetIsClampedToMinus50Plus250()
        {
            double[] ticks = Ticks();
            Assert.AreEqual(250, LatencyMath.Evaluate(ticks, ticks.Select(t => t + 0.290).ToArray()).OffsetMs);
            Assert.AreEqual(-50, LatencyMath.Evaluate(ticks, ticks.Select(t => t - 0.200).ToArray()).OffsetMs);
            LatencyResult r = LatencyMath.Evaluate(ticks, ticks.Select(t => t - 0.200).ToArray());
            Assert.AreEqual(-200.0, r.MeanMs, 1e-6, "the unclamped mean is still reported");
        }

        [Test]
        public void Latency_WirelessAdvice_OnlyAbove120()
        {
            double[] ticks = Ticks();
            Assert.IsFalse(LatencyMath.Evaluate(ticks, ticks.Select(t => t + 0.120).ToArray()).ShowWirelessAdvice);
            Assert.IsTrue(LatencyMath.Evaluate(ticks, ticks.Select(t => t + 0.121).ToArray()).ShowWirelessAdvice);
        }

        [Test]
        public void Latency_MetronomeIs100Bpm_FourCountInAndEightMeasured()
        {
            Assert.AreEqual(0.6, CalibrationFlow.PERIOD_SECONDS, 1e-9);
            Assert.AreEqual(4, CalibrationFlow.COUNT_IN_TICKS);
            Assert.AreEqual(8, CalibrationFlow.MEASURED_TICKS);
            Assert.AreEqual(12.4, LatencyMath.TickTime(4, 10.0, 0.6) + 0.0, 1e-9);
        }

        // ---------- left / right test ----------

        [Test]
        public void Bells_AreTwoLeftTwoRight_InRandomOrder()
        {
            var orders = new HashSet<string>();
            for (int seed = 0; seed < 60; seed++)
            {
                BellSide[] b = BellTest.Generate(new Random(seed));
                Assert.AreEqual(4, b.Length);
                Assert.AreEqual(2, b.Count(s => s == BellSide.Left));
                Assert.AreEqual(2, b.Count(s => s == BellSide.Right));
                orders.Add(string.Join("", b.Select(s => s == BellSide.Left ? "L" : "R")));
            }
            Assert.AreEqual(6, orders.Count, "all six orders turn up");
        }

        [Test]
        public void Bells_HardPan_FollowTheSwapSetting()
        {
            Assert.AreEqual(-1f, BellTest.Pan(BellSide.Left, false));
            Assert.AreEqual(1f, BellTest.Pan(BellSide.Right, false));
            Assert.AreEqual(1f, BellTest.Pan(BellSide.Left, true));
            Assert.AreEqual(-1f, BellTest.Pan(BellSide.Right, true));
        }

        [Test]
        public void Bells_TwoWrongOffersTheSwap_OneDoesNot()
        {
            BellSide L = BellSide.Left, R = BellSide.Right;
            BellSide[] bells = { L, R, L, R };
            Assert.AreEqual(0, BellTest.CountWrong(bells, new[] { L, R, L, R }));
            Assert.AreEqual(1, BellTest.CountWrong(bells, new[] { R, R, L, R }));
            Assert.AreEqual(4, BellTest.CountWrong(bells, new[] { R, L, R, L }));
            Assert.IsFalse(BellTest.OffersSwap(1));
            Assert.IsTrue(BellTest.OffersSwap(2));
            Assert.IsTrue(BellTest.OffersSwap(4));
        }

        // ---------- the flow ----------

        private sealed class FakeAudio : ICalibrationAudio
        {
            public readonly List<float> Bells = new List<float>();
            public readonly List<(double time, bool countIn)> Ticks = new List<(double, bool)>();
            public int Feedback, Stops;
            public void PlayBell(float pan) => Bells.Add(pan);
            public void PlayFeedback() => Feedback++;
            public void ScheduleTick(double dspTime, bool countIn) => Ticks.Add((dspTime, countIn));
            public void StopAll() => Stops++;
        }

        private GameSettings _settings;
        private FakeAudio _audio;
        private CalibrationFlow _flow;
        private double _now;

        [SetUp]
        public void SetUp()
        {
            _settings = new GameSettings(new MemorySettingsStorage());
            _audio = new FakeAudio();
            _flow = new CalibrationFlow(_settings, _audio, new Random(7));
            _now = 100.0;
        }

        private void Advance(double seconds, double step = 0.05)
        {
            for (double t = 0; t < seconds; t += step)
            {
                _now += step;
                _flow.Tick(_now);
            }
        }

        private void Start()
        {
            _flow.Start(_now);
            Assert.AreEqual(CalibrationState.BellIntro, _flow.State);
        }

        /// <summary>Plays the four bells, answering each as <paramref name="answer"/> says (true = correct).</summary>
        private void AnswerBells(Func<int, bool> answer)
        {
            for (int i = 0; i < BellTest.COUNT; i++)
            {
                int guard = 0;
                while (_flow.State != CalibrationState.BellWait && guard++ < 200) Advance(0.05);
                Assert.AreEqual(CalibrationState.BellWait, _flow.State, "bell " + i);
                BellSide right = _flow.Bells[i];
                bool ok = answer(i);
                _flow.Answer(ok ? right : (right == BellSide.Left ? BellSide.Right : BellSide.Left));
            }
        }

        private void RunLatency(Func<double, double?> pressFor)
        {
            int guard = 0;
            while (_flow.State != CalibrationState.LatencyRunning && guard++ < 400) Advance(0.05);
            Assert.AreEqual(CalibrationState.LatencyRunning, _flow.State);
            IReadOnlyList<double> ticks = _flow.MeasuredTicks;
            foreach (double t in ticks)
            {
                double? p = pressFor(t);
                if (p.HasValue) _flow.ActionPressed(p.Value);
            }
            guard = 0;
            while (_flow.State == CalibrationState.LatencyRunning && guard++ < 800) Advance(0.05);
        }

        [Test]
        public void Step1_ShowsTheHeadphonesText_ThenAFirstBellAfterTheIntro()
        {
            Start();
            StringAssert.Contains("Put on your headphones. Strike toward the bell.", _flow.Body);
            Advance(CalibrationFlow.BELL_INTRO_SECONDS - 0.2);
            Assert.AreEqual(0, _audio.Bells.Count);
            Advance(0.4);
            Assert.AreEqual(1, _audio.Bells.Count);
            Assert.AreEqual(CalibrationState.BellWait, _flow.State);
        }

        [Test]
        public void Step1_NextBellComes0Point8SecondsAfterTheAnswer_AndOnlyAfterIt()
        {
            Start();
            Advance(1.6);
            Assert.AreEqual(1, _audio.Bells.Count);
            Advance(5.0); // no time limit: still waiting, no second bell
            Assert.AreEqual(1, _audio.Bells.Count);
            _flow.Answer(_flow.Bells[0]);
            Assert.AreEqual(1, _audio.Feedback, "a short sound, no right/wrong text");
            Advance(0.7);
            Assert.AreEqual(1, _audio.Bells.Count);
            Advance(0.2);
            Assert.AreEqual(2, _audio.Bells.Count);
        }

        [Test]
        public void Step1_BellsAreHardPanned_AndFollowTheSwapSetting()
        {
            _settings.SetSwapChannels(true);
            Start();
            Advance(1.6);
            float expected = BellTest.Pan(_flow.Bells[0], true);
            Assert.AreEqual(expected, _audio.Bells[0]);
            Assert.AreEqual(1f, Math.Abs(_audio.Bells[0]));
        }

        [Test]
        public void Step1_OneWrong_GoesOnToStep2()
        {
            Start();
            AnswerBells(i => i != 2);
            Assert.AreEqual(CalibrationState.LatencyIntro, _flow.State);
            StringAssert.Contains("Press any action key on each tick.", _flow.Body);
        }

        [Test]
        public void Step1_TwoWrong_OffersToSwap()
        {
            Start();
            AnswerBells(i => i >= 2);
            Assert.AreEqual(CalibrationState.SwapPrompt, _flow.State);
            Assert.AreEqual("Your left and right may be swapped.", _flow.Body);
            Assert.AreEqual("Swap channels", _flow.Lines[0].Label);
            Assert.AreEqual("Keep", _flow.Lines[1].Label);
        }

        [Test]
        public void SwapChannels_SetsTheSetting_AndRunsTheFourBellsOnceMore()
        {
            Start();
            AnswerBells(i => false);
            _flow.Confirm(); // Swap channels
            Assert.IsTrue(_settings.SwapChannels);
            Assert.AreEqual(CalibrationState.BellIntro, _flow.State);
            int before = _audio.Bells.Count;
            AnswerBells(i => true);
            Assert.AreEqual(before + 4, _audio.Bells.Count);
            Assert.AreEqual(CalibrationState.LatencyIntro, _flow.State);
        }

        [Test]
        public void SwapChannels_ASecondBadRun_GoesOnAnyway()
        {
            Start();
            AnswerBells(i => false);
            _flow.Confirm();
            AnswerBells(i => false);
            Assert.AreEqual(CalibrationState.LatencyIntro, _flow.State, "never an endless loop");
        }

        [Test]
        public void Keep_LeavesTheSettingAndGoesOn()
        {
            Start();
            AnswerBells(i => false);
            _flow.Move(1);
            _flow.Confirm(); // Keep
            Assert.IsFalse(_settings.SwapChannels);
            Assert.AreEqual(CalibrationState.LatencyIntro, _flow.State);
        }

        [Test]
        public void Step2_SchedulesFourCountInThenEightMeasuredTicks_At0Point6Seconds()
        {
            Start();
            AnswerBells(i => true);
            RunLatency(t => t + 0.05);
            Assert.AreEqual(12, _audio.Ticks.Count);
            Assert.AreEqual(4, _audio.Ticks.Count(t => t.countIn));
            Assert.That(_audio.Ticks.Take(4).All(t => t.countIn), "the count-in comes first");
            for (int i = 1; i < 12; i++) Assert.AreEqual(0.6, _audio.Ticks[i].time - _audio.Ticks[i - 1].time, 1e-9);
            Assert.AreEqual(_audio.Ticks[4].time, _flow.MeasuredTicks[0], 1e-9, "measured ticks are the last eight");
        }

        [Test]
        public void Step2_ShowsTheDelay_AndAcceptSavesIt_ThenReady_ThenFinishes()
        {
            Start();
            AnswerBells(i => true);
            RunLatency(t => t + 0.090);
            Assert.AreEqual(CalibrationState.LatencyResult, _flow.State);
            Assert.AreEqual("Your delay: 90 ms", _flow.Body);
            Assert.AreEqual("Accept", _flow.Lines[0].Label);
            Assert.AreEqual("Retry", _flow.Lines[1].Label);
            Assert.AreEqual(0, _settings.AudioOffsetMs, "nothing is saved before Accept");

            bool finished = false, skipped = true;
            _flow.Finished += s => { finished = true; skipped = s; };
            _flow.Confirm(); // Accept
            Assert.AreEqual(90, _settings.AudioOffsetMs);
            Assert.IsTrue(_settings.Calibrated);
            Assert.AreEqual(CalibrationState.Ready, _flow.State);
            Assert.AreEqual("Ready.", _flow.Body);
            Advance(CalibrationFlow.READY_SECONDS + 0.2);
            Assert.IsTrue(finished);
            Assert.IsFalse(skipped);
            Assert.IsTrue(_flow.IsFinished);
        }

        [Test]
        public void Step2_AboveOneTwentyMs_AddsTheWirelessAdvice()
        {
            Start();
            AnswerBells(i => true);
            RunLatency(t => t + 0.150);
            StringAssert.Contains("Your delay: 150 ms", _flow.Body);
            StringAssert.Contains("Wireless headphones add delay. Wired headphones are recommended.", _flow.Body);
        }

        [Test]
        public void Step2_TooFewPresses_SaysSo_AndRepeatsTheStep()
        {
            Start();
            AnswerBells(i => true);
            int n = 0;
            RunLatency(t => n++ < 5 ? t + 0.05 : (double?)null);
            Assert.AreEqual(CalibrationState.TooFew, _flow.State);
            Assert.AreEqual("Too few presses. Try again.", _flow.Body);
            Advance(CalibrationFlow.TOO_FEW_SECONDS + 0.2);
            Assert.AreEqual(CalibrationState.LatencyIntro, _flow.State, "the step starts again");
            RunLatency(t => t + 0.05);
            Assert.AreEqual(CalibrationState.LatencyResult, _flow.State);
            Assert.AreEqual(24, _audio.Ticks.Count, "the count-in plays again");
        }

        [Test]
        public void Step2_Retry_RunsTheStepAgain_WithoutSaving()
        {
            Start();
            AnswerBells(i => true);
            RunLatency(t => t + 0.05);
            _flow.Move(1);
            _flow.Confirm(); // Retry
            Assert.AreEqual(CalibrationState.LatencyIntro, _flow.State);
            Assert.AreEqual(0, _settings.AudioOffsetMs);
            Assert.IsFalse(_settings.Calibrated);
        }

        [Test]
        public void PressesBeforeTheTicks_AreNotMistakenForTicks()
        {
            Start();
            AnswerBells(i => true);
            int guard = 0;
            while (_flow.State != CalibrationState.LatencyRunning && guard++ < 400) Advance(0.05);
            _flow.ActionPressed(_flow.MeasuredTicks[0] - 2.0);
            _flow.ActionPressed(_flow.MeasuredTicks[0] - 1.0);
            RunLatency(t => t + 0.05);
            Assert.AreEqual(CalibrationState.LatencyResult, _flow.State);
            Assert.AreEqual("Your delay: 50 ms", _flow.Body);
        }

        [Test]
        public void Skip_AtAnyStep_KeepsOffsetZero_SetsTheFlag_AndSilencesTheAudio()
        {
            foreach (int stage in new[] { 0, 1, 2, 3 })
            {
                SetUp();
                Start();
                if (stage >= 1) Advance(1.6);
                if (stage >= 2) AnswerBells(i => false); // swap prompt
                if (stage >= 3) { _flow.Move(1); _flow.Confirm(); } // Keep -> step 2
                bool skipped = false;
                _flow.Finished += s => skipped = s;
                _flow.Skip();
                Assert.IsTrue(skipped, "stage " + stage);
                Assert.IsTrue(_settings.Calibrated, "stage " + stage);
                Assert.AreEqual(0, _settings.AudioOffsetMs, "stage " + stage);
                Assert.Greater(_audio.Stops, 0);
                Assert.IsTrue(_flow.IsFinished);
            }
        }

        [Test]
        public void Skip_IsAlsoAMenuItem_OnBothPrompts()
        {
            Start();
            AnswerBells(i => false);
            Assert.AreEqual("Skip", _flow.Lines[2].Label);
            _flow.Move(-1); // wraps to the last line
            _flow.Confirm();
            Assert.IsTrue(_flow.IsFinished);
            Assert.IsTrue(_flow.WasSkipped);

            SetUp();
            Start();
            AnswerBells(i => true);
            RunLatency(t => t + 0.05);
            Assert.AreEqual("Skip", _flow.Lines[2].Label);
        }

        [Test]
        public void Skip_FromTheMenu_KeepsTheOffsetAlreadySaved()
        {
            _settings.SetAudioOffset(70);
            Start();
            _flow.Skip();
            Assert.AreEqual(70, _settings.AudioOffsetMs);
        }

        [Test]
        public void ANeverCalibratedGame_ShowsTheCalibrationBeforeTheFirstScene_ACalibratedOneDoesNot()
        {
            Assert.IsTrue(BootstrapLoader.NeedsCalibration(_settings));
            _settings.MarkCalibrated();
            Assert.IsFalse(BootstrapLoader.NeedsCalibration(_settings));
        }

        // ---------- assets ----------

        [Test]
        public void MenuSounds_HaveAllFiveSounds_TheCalibrationOnesReal()
        {
            MenuSoundsConfig c = MenuSoundsConfig.Load();
            Assert.IsNotNull(c, "Resources/SightlessMenuSounds.asset");
            Assert.AreEqual("sfx_ui_move_ph", c.UiMove.name);
            Assert.AreEqual("sfx_ui_confirm_ph", c.UiConfirm.name);
            Assert.AreEqual("sfx_calib_bell", c.CalibBell.name);
            Assert.AreEqual("sfx_calib_tick", c.CalibTick.name);
            Assert.AreEqual("sfx_calib_countin", c.CalibCountIn.name);
        }

        [Test]
        public void BootstrapScene_HasTheLoader_AndComesFirstInTheBuild()
        {
            var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            try
            {
                var loader = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BootstrapLoader>(true)).ToArray();
                Assert.AreEqual(1, loader.Length);
                Assert.AreEqual("Prologue", loader[0].NextScene);
                Assert.AreEqual("Assets/_Project/Scenes/Bootstrap.unity", UnityEditor.EditorBuildSettings.scenes[0].path);
            }
            finally { EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); }
        }
    }
}
