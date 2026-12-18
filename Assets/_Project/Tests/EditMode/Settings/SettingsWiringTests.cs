using System.Reflection;
using NUnit.Framework;
using Sightless.Audio;
using Sightless.Combat;
using Sightless.Dialogue;
using Sightless.Settings;
using Sightless.Tests.Combat;
using UnityEngine;

namespace Sightless.Tests.Settings
{
    /// <summary>DEV-11 section 2: the saved settings reach the places that use them, live.</summary>
    public sealed class SettingsWiringTests
    {
        private GameSettings _settings;
        private GameObject _go;
        private AudioClip _clip;

        [SetUp]
        public void SetUp()
        {
            _settings = new GameSettings(new MemorySettingsStorage());
            GameSettings.SetShared(_settings);
            _clip = AudioClip.Create("c", 22050, 1, 44100, false);
        }

        [TearDown]
        public void TearDown()
        {
            GameSettings.SetShared(null);
            if (_go != null) Object.DestroyImmediate(_go);
            Object.DestroyImmediate(_clip);
        }

        private AudioCueScheduler NewScheduler()
        {
            _go = new GameObject("scheduler");
            var s = _go.AddComponent<AudioCueScheduler>();
            s.SetClock(new FakeClock(5.0));
            return s;
        }

        private static float SourcePan(AudioCueScheduler s) => s.GetComponentInChildren<AudioSource>().panStereo;

        [Test]
        public void Scheduler_KeepsThePan_WhileChannelsAreNotSwapped()
        {
            AudioCueScheduler s = NewScheduler();
            ScheduledCue cue = s.Schedule(_clip, 5.2, new CueMix(0.6f));
            Assert.AreEqual(0.6f, SourcePan(s), 1e-6f);
            Assert.AreEqual(0.6f, s.PanOf(cue).Value, 1e-6f);
        }

        [Test]
        public void Scheduler_InvertsEveryPan_WhileChannelsAreSwapped()
        {
            _settings.SetSwapChannels(true);
            AudioCueScheduler s = NewScheduler();
            ScheduledCue cue = s.Schedule(_clip, 5.2, new CueMix(0.6f));
            Assert.AreEqual(-0.6f, SourcePan(s), 1e-6f, "the source is panned the other way");
            Assert.AreEqual(0.6f, s.PanOf(cue).Value, 1e-6f, "the game still reads the pan it meant");

            Assert.IsTrue(s.SetPan(cue, -1f));
            Assert.AreEqual(1f, SourcePan(s), 1e-6f);
            s.PlayNow(_clip, new CueMix(-0.3f));
            Assert.That(s.GetComponentsInChildren<AudioSource>(), Has.Some.Matches<AudioSource>(a => Mathf.Approximately(a.panStereo, 0.3f)));
        }

        [Test]
        public void Director_SubtractsTheCalibratedOffset_AlsoWhenItChangesLater()
        {
            _go = new GameObject("combat");
            var scheduler = _go.AddComponent<AudioCueScheduler>();
            var director = _go.AddComponent<CombatDirector>();
            var so = new UnityEditor.SerializedObject(director);
            so.FindProperty("scheduler").objectReferenceValue = scheduler;
            so.ApplyModifiedPropertiesWithoutUndo();
            _settings.SetAudioOffset(80);
            director.Initialize(new FakeClock(1.0));
            Assert.AreEqual(0.080, director.Resolver.AudioOffsetSeconds, 1e-9);

            _settings.SetAudioOffset(130);
            typeof(CombatDirector).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(director, null);
            Assert.AreEqual(0.130, director.Resolver.AudioOffsetSeconds, 1e-9);
        }

        [Test]
        public void Dialogue_TypesAtTheChosenSpeed()
        {
            _go = new GameObject("dialogue");
            var runner = _go.AddComponent<DialogueRunner>();
            Assert.AreEqual(40f, runner.Settings.charactersPerSecond);
            _settings.SetTextSpeed(TextSpeed.Slow);
            Assert.AreEqual(25f, runner.Settings.charactersPerSecond);
            _settings.SetTextSpeed(TextSpeed.Fast);
            Assert.AreEqual(70f, runner.Settings.charactersPerSecond);
        }
    }
}
