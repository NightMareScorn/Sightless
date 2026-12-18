using System.Collections.Generic;
using NUnit.Framework;
using Sightless.Audio;

namespace Sightless.Tests.Audio
{
    /// <summary>AUD-04 section 1: step timing, surface, variants, the idle timer, silence and the 14 u cut.</summary>
    public sealed class EnemyPresenceModelTests
    {
        private const float DT = 1f / 60f;
        private readonly List<PresenceCue> _cues = new List<PresenceCue>();
        private double _now;
        private float _next;

        [SetUp]
        public void SetUp()
        {
            _cues.Clear();
            _now = 0.0;
        }

        private EnemyPresenceModel NewModel(float random = 0.5f)
        {
            _next = random;
            _now = 0.0;
            _cues.Clear();
            return new EnemyPresenceModel(EnemyPresenceSettings.Default, () => _next);
        }

        /// <summary>Walks <paramref name="seconds"/> at <paramref name="speed"/> u/s, one tick per frame.</summary>
        private void Walk(EnemyPresenceModel m, float speed, float seconds, PresenceSurface surface = PresenceSurface.Stone,
            bool silent = false)
        {
            int frames = (int)(seconds / DT);
            for (int i = 0; i < frames; i++)
            {
                _now += DT;
                m.Tick(new EnemyPresenceInput { Now = _now, Moved = speed * DT, Silent = silent, Surface = surface }, _cues);
            }
        }

        private void Stand(EnemyPresenceModel m, float seconds, bool silent = false) => Walk(m, 0f, seconds, PresenceSurface.Stone, silent);

        [Test]
        public void Patrol_StepsEverySixTenthsOfASecond()
        {
            EnemyPresenceModel m = NewModel();
            Walk(m, 1.5f, 6f);
            Assert.AreEqual(10, _cues.Count, 1, "1.5 u/s over 6 s = 9 u = 10 steps of 0.9 u");
        }

        [Test]
        public void Chase_StepsFasterThanPatrol()
        {
            EnemyPresenceModel patrol = NewModel();
            Walk(patrol, 1.5f, 3f);
            int slow = _cues.Count;
            EnemyPresenceModel chase = NewModel();
            Walk(chase, 3.5f, 3f);
            Assert.Greater(_cues.Count, slow * 2, "3.5 u/s steps about 2.3 times as often as 1.5 u/s");
            Assert.AreEqual(3.5f * 3f / 0.9f, _cues.Count, 1.5f);
        }

        [Test]
        public void ARunOfSteps_IsOneStepPerDistance_NotPerFrame()
        {
            EnemyPresenceModel m = NewModel();
            Walk(m, 3.5f, 0.2f); // 0.7 u: not yet one step
            Assert.AreEqual(0, _cues.Count);
            Walk(m, 3.5f, 0.1f); // 1.05 u
            Assert.AreEqual(1, _cues.Count);
        }

        [TestCase(PresenceSurface.Stone)]
        [TestCase(PresenceSurface.Wood)]
        public void Steps_UseTheSurfaceTheyAreTakenOn(PresenceSurface surface)
        {
            EnemyPresenceModel m = NewModel();
            Walk(m, 3f, 2f, surface);
            Assert.IsNotEmpty(_cues);
            foreach (PresenceCue c in _cues)
            {
                Assert.AreEqual(PresenceKind.Step, c.Kind);
                Assert.AreEqual(surface, c.Surface);
            }
        }

        [Test]
        public void StepVariants_NeverRepeatInARow_AndStayInRange()
        {
            var rng = new System.Random(3);
            var m = new EnemyPresenceModel(EnemyPresenceSettings.Default, () => (float)rng.NextDouble());
            Walk(m, 3.5f, 20f, PresenceSurface.Stone);
            Walk(m, 3.5f, 20f, PresenceSurface.Wood);
            int lastStone = -1, lastWood = -1;
            foreach (PresenceCue c in _cues)
            {
                Assert.That(c.Variant, Is.InRange(0, 3));
                if (c.Surface == PresenceSurface.Stone) { Assert.AreNotEqual(lastStone, c.Variant); lastStone = c.Variant; }
                else { Assert.AreNotEqual(lastWood, c.Variant); lastWood = c.Variant; }
            }
        }

        [Test]
        public void Pitch_StaysWithinFourPercent()
        {
            var rng = new System.Random(11);
            var m = new EnemyPresenceModel(EnemyPresenceSettings.Default, () => (float)rng.NextDouble());
            Walk(m, 3.5f, 30f);
            Assert.IsNotEmpty(_cues);
            foreach (PresenceCue c in _cues) Assert.That(c.Pitch, Is.InRange(0.96f, 1.04f));
            Assert.AreEqual(0.04f, EnemyPresenceSettings.Default.PitchVariation, 1e-6f);
        }

        [Test]
        public void Standing_BreathsOrArmorsEveryOneAndAHalfToThreeSeconds()
        {
            var rng = new System.Random(5);
            var m = new EnemyPresenceModel(EnemyPresenceSettings.Default, () => (float)rng.NextDouble());
            var times = new List<double>();
            for (int i = 0; i < 60 * 60; i++)
            {
                _now += DT;
                int before = _cues.Count;
                m.Tick(new EnemyPresenceInput { Now = _now }, _cues);
                if (_cues.Count > before) times.Add(_now);
            }
            Assert.GreaterOrEqual(times.Count, 18, "60 s at 1.5 to 3 s each");
            Assert.LessOrEqual(times.Count, 41);
            for (int i = 1; i < times.Count; i++) Assert.That(times[i] - times[i - 1], Is.InRange(1.5 - 0.02, 3.0 + 0.02));
            foreach (PresenceCue c in _cues) Assert.IsTrue(c.Kind == PresenceKind.Breath || c.Kind == PresenceKind.Armor);
        }

        [Test]
        public void Standing_FirstSoundWaitsTheFullInterval()
        {
            EnemyPresenceModel m = NewModel(0f); // shortest wait: 1.5 s
            Stand(m, 1.4f);
            Assert.AreEqual(0, _cues.Count);
            Stand(m, 0.2f);
            Assert.AreEqual(1, _cues.Count);
        }

        [Test]
        public void IdleVariants_NeverRepeatPerKind()
        {
            var rng = new System.Random(21);
            var m = new EnemyPresenceModel(EnemyPresenceSettings.Default, () => (float)rng.NextDouble());
            Stand(m, 400f);
            int lastBreath = -1, lastArmor = -1;
            foreach (PresenceCue c in _cues)
            {
                Assert.That(c.Variant, Is.InRange(0, 1));
                if (c.Kind == PresenceKind.Breath) { Assert.AreNotEqual(lastBreath, c.Variant); lastBreath = c.Variant; }
                else { Assert.AreNotEqual(lastArmor, c.Variant); lastArmor = c.Variant; }
            }
        }

        [Test]
        public void Walking_NeverBreathes()
        {
            EnemyPresenceModel m = NewModel();
            Walk(m, 1.5f, 30f);
            Assert.That(_cues, Has.All.Matches<PresenceCue>(c => c.Kind == PresenceKind.Step));
        }

        [Test]
        public void StoppingMidWalk_StartsAFreshWait_AfterTheHold()
        {
            EnemyPresenceModel m = NewModel(0f);
            Walk(m, 3f, 1f);
            _cues.Clear();
            Stand(m, 1.5f); // hold 0.15 s, then a 1.5 s wait
            Assert.AreEqual(0, _cues.Count);
            Stand(m, 0.3f);
            Assert.AreEqual(1, _cues.Count);
        }

        [Test]
        public void Silent_MakesNoSound_WhetherWalkingOrStanding()
        {
            EnemyPresenceModel m = NewModel(0f);
            Walk(m, 3.5f, 5f, silent: true);
            Stand(m, 20f, silent: true);
            Assert.AreEqual(0, _cues.Count);
        }

        [Test]
        public void AfterSilence_TheWaitStartsAgain_NotAtOnce()
        {
            EnemyPresenceModel m = NewModel(0f);
            Stand(m, 1.4f);
            Stand(m, 5f, silent: true); // the timer would have been long past
            Stand(m, 1.4f);
            Assert.AreEqual(0, _cues.Count, "a fresh 1.5 s wait after the attack, not an instant breath");
            Stand(m, 0.3f);
            Assert.AreEqual(1, _cues.Count);
        }

        [Test]
        public void Silent_DropsTheDistanceWalked()
        {
            EnemyPresenceModel m = NewModel();
            Walk(m, 3f, 0.25f); // 0.75 u, nearly a step
            Walk(m, 3f, 0.1f, silent: true);
            Walk(m, 3f, 0.1f); // 0.3 u more: would have made a step if the 0.75 u had been kept
            Assert.AreEqual(0, _cues.Count);
        }

        [Test]
        public void ATeleport_IsNotAWalk()
        {
            EnemyPresenceModel m = NewModel();
            _now += DT;
            m.Tick(new EnemyPresenceInput { Now = _now, Moved = 0f }, _cues); // the component passes 0 for a teleport
            Assert.AreEqual(0, _cues.Count);
        }

        [TestCase(0f, 1f)]
        [TestCase(12f, 1f)]
        [TestCase(13f, 0.5f)]
        [TestCase(14f, 0f)]
        [TestCase(30f, 0f)]
        public void DistanceFade_RunsFromTwelveToFourteenUnits(float distance, float factor)
        {
            Assert.AreEqual(factor, EnemyPresenceModel.DistanceFade(distance, EnemyPresenceSettings.Default), 1e-4f);
        }

        [Test]
        public void BeyondFourteenUnits_IsInaudible_InsideItIsNot()
        {
            EnemyPresenceSettings s = EnemyPresenceSettings.Default;
            Assert.IsTrue(EnemyPresenceModel.IsAudible(13.9f, s));
            Assert.IsFalse(EnemyPresenceModel.IsAudible(14f, s));
            Assert.IsFalse(EnemyPresenceModel.IsAudible(20f, s));
            Assert.AreEqual(-80f, EnemyPresenceModel.DistanceFadeDb(14f, s), 1e-3f);
            Assert.AreEqual(0f, EnemyPresenceModel.DistanceFadeDb(5f, s), 1e-3f);
            Assert.AreEqual(-6.02f, EnemyPresenceModel.DistanceFadeDb(13f, s), 0.01f);
        }

        [Test]
        public void ADartThrower_ThatNeverMoves_OnlyBreathesAndRustles()
        {
            var rng = new System.Random(8);
            var m = new EnemyPresenceModel(EnemyPresenceSettings.Default, () => (float)rng.NextDouble());
            Stand(m, 60f);
            Assert.IsNotEmpty(_cues);
            Assert.That(_cues, Has.None.Matches<PresenceCue>(c => c.Kind == PresenceKind.Step));
        }
    }
}
