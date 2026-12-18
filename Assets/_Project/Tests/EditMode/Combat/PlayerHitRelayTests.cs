using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Sightless.Audio;
using Sightless.Combat;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.Combat
{
    /// <summary>
    /// DEV-08 (GDD 2.6): the <see cref="CombatDirector"/> is the one place that says "the player was hit": an unanswered
    /// attack raises <see cref="CombatDirector.PlayerHit"/> with the attack's damage; while any invulnerability source
    /// says so it raises <see cref="CombatDirector.PlayerHitAbsorbed"/> instead, and no hit-taken sound plays.
    /// </summary>
    public class PlayerHitRelayTests
    {
        private const double T = 10.0;
        private const int DAMAGE = 20;
        private static readonly AttackSpec SABER = new AttackSpec("Saber", CombatResponse.Parry, DAMAGE);

        private FakeClock _clock;
        private GameObject _go;
        private CombatDirector _director;
        private AudioCueScheduler _scheduler;
        private CombatAudioConfig _audio;
        private AudioClip _hitClip;
        private readonly List<int> _hits = new List<int>();
        private int _absorbed;

        [SetUp]
        public void SetUp()
        {
            _clock = new FakeClock(T - 1.0);
            _go = new GameObject("Combat");
            _scheduler = _go.AddComponent<AudioCueScheduler>();
            _director = _go.AddComponent<CombatDirector>();
            _audio = ScriptableObject.CreateInstance<CombatAudioConfig>();
            _hitClip = AudioClip.Create("hit", 4410, 1, 44100, false);
            var so = new SerializedObject(_audio);
            SerializedProperty hitClips = so.FindProperty("hitTakenClips");
            hitClips.arraySize = 1;
            hitClips.GetArrayElementAtIndex(0).objectReferenceValue = _hitClip;
            so.ApplyModifiedPropertiesWithoutUndo();
            Assign(_director, "scheduler", _scheduler);
            Assign(_director, "audioConfig", _audio);
            _director.Initialize(_clock);
            _hits.Clear();
            _absorbed = 0;
            _director.PlayerHit += (r, damage) => _hits.Add(damage);
            _director.PlayerHitAbsorbed += r => _absorbed++;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_go);
            Object.DestroyImmediate(_audio);
            Object.DestroyImmediate(_hitClip);
        }

        private static void Assign(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private void Land(double activeTime)
        {
            _director.Resolver.RegisterAttack(SABER, CombatSide.Left, activeTime);
            _clock.Now = activeTime + 0.5; // past late tolerance + grace
            _director.Resolver.Tick();
        }

        [Test]
        public void UnansweredAttack_RaisesPlayerHit_WithTheAttacksDamage()
        {
            Land(T);

            CollectionAssert.AreEqual(new[] { DAMAGE }, _hits);
            Assert.AreEqual(0, _absorbed);
        }

        [Test]
        public void Invulnerable_RaisesAbsorbed_NotPlayerHit()
        {
            _director.AddInvulnerability(() => true);

            Land(T);

            Assert.IsEmpty(_hits);
            Assert.AreEqual(1, _absorbed);
        }

        [Test]
        public void TwoSources_AnyOneMakesThePlayerInvulnerable()
        {
            bool counter = false, respawn = false;
            _director.AddInvulnerability(() => counter);
            _director.AddInvulnerability(() => respawn);

            Assert.IsFalse(_director.IsPlayerInvulnerable);
            respawn = true;
            Assert.IsTrue(_director.IsPlayerInvulnerable);
            respawn = false;
            counter = true;
            Assert.IsTrue(_director.IsPlayerInvulnerable);
        }

        [Test]
        public void RemovedSource_NoLongerCounts()
        {
            System.Func<bool> always = () => true;
            _director.AddInvulnerability(always);
            _director.RemoveInvulnerability(always);

            Assert.IsFalse(_director.IsPlayerInvulnerable);
        }

        [Test]
        public void HitTakenSound_PlaysForAHit_AndNotWhileInvulnerable()
        {
            var feedback = _go.AddComponent<CombatFeedbackAudio>();
            Assign(feedback, "combat", _director);
            Invoke(feedback, "OnEnable");

            _director.AddInvulnerability(() => _clock.Now < T + 1.0);
            Land(T); // absorbed (Counter / respawn i-frames)
            Assert.AreEqual(0, _scheduler.BusyVoiceCount, "no hit sound while invulnerable");

            Land(T + 2.0);
            Assert.AreEqual(1, _scheduler.BusyVoiceCount, "a hit that hurts plays the hit sound");
        }

        private static void Invoke(object target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                ?.Invoke(target, null);
    }
}
