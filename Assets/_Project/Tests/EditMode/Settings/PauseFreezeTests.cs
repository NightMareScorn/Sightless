using NUnit.Framework;
using Sightless.Audio;
using Sightless.Core.Timing;
using Sightless.Tests.Combat;
using Sightless.UI;
using UnityEngine;

namespace Sightless.Tests.Settings
{
    /// <summary>DEV-11 section 3: a paused game is frozen exactly and carries on from where it stopped.</summary>
    public sealed class PauseFreezeTests
    {
        private double _dsp, _unscaled;

        [SetUp]
        public void SetUp()
        {
            _dsp = 100.0;
            _unscaled = 50.0;
            GamePause.Reset(() => _dsp, () => _unscaled);
        }

        [TearDown]
        public void TearDown() => GamePause.Reset();

        [Test]
        public void NotPaused_TheGameClockIsTheRawClock()
        {
            Assert.IsFalse(GamePause.IsPaused);
            Assert.AreEqual(104.0, GamePause.GameDsp(104.0));
            Assert.AreEqual(54.0, GamePause.UnscaledNow + 4.0);
            Assert.AreEqual(7.0, GamePause.RawDsp(7.0));
        }

        [Test]
        public void WhilePaused_BothClocksStandStill()
        {
            _dsp = 110.0;
            _unscaled = 60.0;
            GamePause.Set(true);
            _dsp = 125.0;
            _unscaled = 75.0;
            Assert.AreEqual(110.0, GamePause.GameDsp(_dsp), 1e-9);
            Assert.AreEqual(60.0, GamePause.UnscaledNow, 1e-9);
        }

        [Test]
        public void AfterTheResume_TheClocksGoOnFromWhereTheyStopped()
        {
            _dsp = 110.0;
            _unscaled = 60.0;
            GamePause.Set(true);
            _dsp = 124.0; // 14 s in the menu
            _unscaled = 74.0;
            GamePause.Set(false);
            Assert.AreEqual(110.0, GamePause.GameDsp(_dsp), 1e-9, "no time passed in the game");
            _dsp += 0.5;
            _unscaled += 0.5;
            Assert.AreEqual(110.5, GamePause.GameDsp(_dsp), 1e-9);
            Assert.AreEqual(60.5, GamePause.UnscaledNow, 1e-9);
            Assert.AreEqual(124.5, GamePause.RawDsp(110.5), 1e-9, "PlayScheduled gets the raw time");
        }

        [Test]
        public void SeveralPauses_AddUp()
        {
            _dsp = 101.0; GamePause.Set(true);
            _dsp = 103.0; GamePause.Set(false);
            _dsp = 110.0; GamePause.Set(true);
            _dsp = 115.0; GamePause.Set(false);
            Assert.AreEqual(7.0, GamePause.PausedDspTotal, 1e-9);
            Assert.AreEqual(115.0 - 7.0, GamePause.GameDsp(115.0), 1e-9);
        }

        [Test]
        public void Set_RaisesChangedOncePerChange_WithTheTimesAlreadyUpdated()
        {
            int raised = 0;
            double seenWhileResuming = -1;
            void OnChanged(bool paused)
            {
                raised++;
                if (!paused) seenWhileResuming = GamePause.GameDsp(_dsp);
            }
            GamePause.Changed += OnChanged;
            try
            {
                _dsp = 105.0; GamePause.Set(true);
                GamePause.Set(true);
                _dsp = 109.0; GamePause.Set(false);
                GamePause.Set(false);
            }
            finally { GamePause.Changed -= OnChanged; }
            Assert.AreEqual(2, raised);
            Assert.AreEqual(105.0, seenWhileResuming, 1e-9);
        }

        [TestCase(true, false, 0f, false)]
        [TestCase(false, false, 0f, true)] // dead or moved back to SafeGround
        [TestCase(true, true, 0f, true)]   // Shrine teleport
        [TestCase(true, false, 0.4f, true)] // a fade
        public void EscPauseIsBlocked_WhenDead_Teleporting_OrFading(bool playing, bool teleporting, float dark, bool blocked) =>
            Assert.AreEqual(blocked, PauseController.IsPauseBlocked(playing, teleporting, dark));

        [Test]
        public void Scheduler_StopsCuesNotStartedYet_AndSchedulesThemAgainOnResume()
        {
            var go = new GameObject("scheduler");
            var clip = AudioClip.Create("c", 22050, 1, 44100, false);
            try
            {
                var scheduler = go.AddComponent<AudioCueScheduler>();
                scheduler.SetClock(new FakeClock(5.0));
                scheduler.Schedule(clip, 5.4, CueMix.Center);   // Tell 2 still to come
                scheduler.PlayNow(clip, CueMix.Center);          // already sounding
                Assert.AreEqual(0, scheduler.DeferredCount);

                scheduler.OnGamePauseChanged(true);
                Assert.AreEqual(1, scheduler.DeferredCount, "only the cue that had not started");

                scheduler.OnGamePauseChanged(false);
                Assert.AreEqual(0, scheduler.DeferredCount);
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(clip);
            }
        }

        private sealed class OffsetClock : IGameClock
        {
            public double Now => 5.0;
            public double ToDspTime(double gameTime) => gameTime + 1000.0;
        }

        [Test]
        public void GameClock_ToDspTime_DefaultsToTheSameTime_ForClocksThatDoNotPause()
        {
            IGameClock plain = new FakeClock(3.0);
            Assert.AreEqual(8.5, plain.ToDspTime(8.5));
            IGameClock shifted = new OffsetClock();
            Assert.AreEqual(1008.5, shifted.ToDspTime(8.5));
        }
    }
}
