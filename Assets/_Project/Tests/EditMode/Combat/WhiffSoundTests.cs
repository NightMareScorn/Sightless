using NUnit.Framework;
using Sightless.Audio;
using Sightless.Combat;
using UnityEngine;

namespace Sightless.Tests.Combat
{
    /// <summary>DEV-05: early whiff (attack incoming) is quieter and shorter; a plain whiff is unchanged.</summary>
    public class WhiffSoundTests
    {
        private const double T = 10.0;
        private CombatAudioConfig _cfg;
        private AudioClip _whiff;
        private AudioClip _early;

        [SetUp]
        public void SetUp()
        {
            _cfg = ScriptableObject.CreateInstance<CombatAudioConfig>();
            _whiff = AudioClip.Create("whiff", 8820, 1, 44100, false);
            _early = AudioClip.Create("early", 3528, 1, 44100, false);
            var so = new UnityEditor.SerializedObject(_cfg);
            UnityEditor.SerializedProperty swings = so.FindProperty("whiffClips");
            swings.arraySize = 1;
            swings.GetArrayElementAtIndex(0).objectReferenceValue = _whiff;
            so.FindProperty("earlyWhiffClip").objectReferenceValue = _early;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_cfg);
            Object.DestroyImmediate(_whiff);
            Object.DestroyImmediate(_early);
        }

        private static JudgementRecord Whiff(IncomingAttack attack) =>
            new JudgementRecord(CombatResult.Whiff, HitReason.None, attack, CombatResponse.Parry,
                CombatSide.Left, double.NaN, T - 0.3, T - 0.3, false);

        [Test]
        public void WhiffWithAttack_UsesEarlyClip_TenDbQuieter()
        {
            var resolver = new CombatResolver(new FakeClock(T - 2.0), JudgementWindows.GddDefault);
            IncomingAttack attack = resolver.RegisterAttack(new AttackSpec("Saber", CombatResponse.Parry, 20),
                CombatSide.Left, T, 1.0);

            CombatFeedbackAudio.WhiffSound(_cfg, Whiff(attack), 0, out AudioClip clip, out float db);

            Assert.AreSame(_early, clip);
            Assert.AreEqual(_cfg.WhiffVolumeDb - 10f, db, 1e-4f);
        }

        [Test]
        public void WhiffWithoutAttack_KeepsNormalSwing()
        {
            CombatFeedbackAudio.WhiffSound(_cfg, Whiff(null), 0, out AudioClip clip, out float db);

            Assert.AreSame(_whiff, clip);
            Assert.AreEqual(_cfg.WhiffVolumeDb, db, 1e-4f);
        }
    }
}
