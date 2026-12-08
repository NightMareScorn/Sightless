using NUnit.Framework;
using Sightless.Audio;
using Sightless.Combat;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.Combat
{
    /// <summary>
    /// DEV-07: the Stagger sound is panned to the staggered enemy (GDD 3.5), an attack with its own result
    /// sounds uses them instead of the Parry sounds, and a pitch variation of 0 never changes the pitch.
    /// </summary>
    public class EnemySoundTests
    {
        private const float VOLUME_DB = -4f;
        private const float DISTANCE = 4f;

        private AttackDefinition _attack;
        private AudioClip _perfect;
        private AudioClip _partial;

        [SetUp]
        public void SetUp()
        {
            _attack = ScriptableObject.CreateInstance<AttackDefinition>();
            _perfect = AudioClip.Create("perfect", 4410, 1, 44100, false);
            _partial = AudioClip.Create("partial", 4410, 1, 44100, false);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_attack);
            Object.DestroyImmediate(_perfect);
            Object.DestroyImmediate(_partial);
        }

        private void SetOwnClips()
        {
            var so = new SerializedObject(_attack);
            SerializedProperty perfect = so.FindProperty("perfectResultClips");
            perfect.arraySize = 1;
            perfect.GetArrayElementAtIndex(0).objectReferenceValue = _perfect;
            SerializedProperty partial = so.FindProperty("partialResultClips");
            partial.arraySize = 1;
            partial.GetArrayElementAtIndex(0).objectReferenceValue = _partial;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        [TestCase(-DISTANCE, -1f)]
        [TestCase(DISTANCE, 1f)]
        public void StaggerSound_IsPannedToTheEnemy(float dx, float expectedSign)
        {
            CueMix mix = CombatFeedbackAudio.EnemyMix(SpatialAudioSettings.GddDefault, false, new Vector2(dx, 0f), VOLUME_DB);

            Assert.AreEqual(expectedSign, Mathf.Sign(mix.Pan));
            Assert.GreaterOrEqual(Mathf.Abs(mix.Pan), SpatialAudioSettings.GddDefault.MinPan);
        }

        [Test]
        public void StaggerSound_FollowsTheStereoSwap()
        {
            CueMix mix = CombatFeedbackAudio.EnemyMix(SpatialAudioSettings.GddDefault, true, new Vector2(DISTANCE, 0f), VOLUME_DB);
            Assert.Less(mix.Pan, 0f);
        }

        [Test]
        public void StaggerSound_FarAway_IsQuieterThanNearby()
        {
            CueMix near = CombatFeedbackAudio.EnemyMix(SpatialAudioSettings.GddDefault, false, new Vector2(2f, 0f), VOLUME_DB);
            CueMix far = CombatFeedbackAudio.EnemyMix(SpatialAudioSettings.GddDefault, false, new Vector2(10f, 0f), VOLUME_DB);
            Assert.Less(far.VolumeDb, near.VolumeDb);
        }

        [Test]
        public void AttackWithoutOwnSounds_UsesTheParrySounds()
        {
            Assert.IsNull(AttackDefinition.OwnResultClips(_attack, CombatResult.Perfect));
            Assert.IsNull(AttackDefinition.OwnResultClips(_attack, CombatResult.Partial));
        }

        [Test]
        public void AttackWithOwnSounds_UsesThemForPerfectAndPartial_Only()
        {
            SetOwnClips();

            Assert.AreSame(_perfect, AttackDefinition.OwnResultClips(_attack, CombatResult.Perfect)[0]);
            Assert.AreSame(_partial, AttackDefinition.OwnResultClips(_attack, CombatResult.Partial)[0]);
            Assert.IsNull(AttackDefinition.OwnResultClips(_attack, CombatResult.Hit));
            Assert.IsNull(AttackDefinition.OwnResultClips(_attack, CombatResult.Whiff));
        }

        [Test]
        public void RandomPitch_WithZeroVariation_IsAlwaysOne()
        {
            var rng = new System.Random(7);
            for (int i = 0; i < 100; i++) Assert.AreEqual(1f, AttackDefinition.RandomPitch(0f, rng));
        }

        [Test]
        public void RandomPitch_StaysWithinTheVariation()
        {
            var rng = new System.Random(7);
            for (int i = 0; i < 100; i++)
            {
                float p = AttackDefinition.RandomPitch(0.03f, rng);
                Assert.That(p, Is.InRange(0.97f, 1.03f));
            }
        }
    }
}
