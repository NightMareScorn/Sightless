using NUnit.Framework;
using Sightless.Audio;
using UnityEngine;

namespace Sightless.Tests.Combat
{
    /// <summary>DEV-07: the pan of a cue can follow something moving (the reflected darts) while it plays.</summary>
    public class AudioCueSchedulerPanTests
    {
        private const double T0 = 5.0;

        private GameObject _go;
        private AudioCueScheduler _scheduler;
        private AudioClip _clip;
        private FakeClock _clock;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("scheduler");
            _scheduler = _go.AddComponent<AudioCueScheduler>();
            _clock = new FakeClock(T0);
            _scheduler.SetClock(_clock);
            _clip = AudioClip.Create("return", 15000, 1, 44100, false); // ~0.34 s
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_go);
            Object.DestroyImmediate(_clip);
        }

        [Test]
        public void AttackTells_HoldDuckingUntilTheLastOverlapEnds()
        {
            double start = T0 + 0.1;
            double second = start + _clip.length / 2;
            _scheduler.Schedule(_clip, start, new CueMix(0f));
            _scheduler.Schedule(_clip, second, new CueMix(0f));
            Assert.IsFalse(_scheduler.IsAttackTellSounding);

            _clock.Now = start;
            Assert.IsTrue(_scheduler.IsAttackTellSounding);
            _clock.Now = start + _clip.length + 0.001;
            Assert.IsTrue(_scheduler.IsAttackTellSounding);
            _clock.Now = second + _clip.length;
            Assert.IsFalse(_scheduler.IsAttackTellSounding);
        }

        [Test]
        public void CanceledTellAndDartCue_DoNotDuck()
        {
            double start = T0 + 0.1;
            ScheduledCue canceled = _scheduler.Schedule(_clip, start, new CueMix(0f));
            Assert.IsTrue(_scheduler.Cancel(canceled));
            _scheduler.Schedule(_clip, start, new CueMix(0f), CueRoute.Tells);

            _clock.Now = start;
            Assert.IsFalse(_scheduler.IsAttackTellSounding);
        }

        [Test]
        public void SetPan_ChangesAScheduledCue()
        {
            ScheduledCue cue = _scheduler.Schedule(_clip, T0 + 0.1, new CueMix(0f));

            Assert.IsTrue(_scheduler.SetPan(cue, -0.8f));
            Assert.AreEqual(-0.8f, _scheduler.PanOf(cue).Value, 1e-6f);
        }

        [Test]
        public void SetPan_OnAFinishedCue_ReturnsFalse()
        {
            ScheduledCue cue = _scheduler.Schedule(_clip, T0 + 0.1, new CueMix(0f));
            _clock.Now = T0 + 2.0;

            Assert.IsFalse(_scheduler.SetPan(cue, 0.5f));
            Assert.IsNull(_scheduler.PanOf(cue));
        }

        [Test]
        public void SetPan_OnAnInvalidHandle_ReturnsFalse()
        {
            Assert.IsFalse(_scheduler.SetPan(default, 0.5f));
        }

        [Test]
        public void SetPan_ClampsToTheStereoRange()
        {
            ScheduledCue cue = _scheduler.Schedule(_clip, T0 + 0.1, new CueMix(0f));
            _scheduler.SetPan(cue, 3f);
            Assert.AreEqual(1f, _scheduler.PanOf(cue).Value, 1e-6f);
        }
    }
}
