using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Sightless.Audio;
using Sightless.Enemies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Sightless.Tests.Audio
{
    /// <summary>AUD-04: the presence config, where the presence component sits, the mixer structure of the hit muffle and the real clips.</summary>
    public sealed class Aud04AssetTests
    {
        private const string PRESENCE = "Assets/_Project/Data/Config/EnemyPresenceConfig.asset";
        private const string MIXER = "Assets/_Project/Audio/SightlessMixer.mixer";

        private static void AssertNames(System.Collections.Generic.IReadOnlyList<AudioClip> clips, params string[] names) =>
            CollectionAssert.AreEqual(names, clips.Select(c => c != null ? c.name : "<null>").ToArray());

        [Test]
        public void PresenceConfig_HasTheClips_AndTheSpecLevels()
        {
            var c = AssetDatabase.LoadAssetAtPath<EnemyPresenceConfig>(PRESENCE);
            Assert.IsNotNull(c, PRESENCE);
            AssertNames(c.StoneSteps, "sfx_enemy_step_stone_a", "sfx_enemy_step_stone_b", "sfx_enemy_step_stone_c", "sfx_enemy_step_stone_d");
            AssertNames(c.WoodSteps, "sfx_enemy_step_wood_a", "sfx_enemy_step_wood_b", "sfx_enemy_step_wood_c", "sfx_enemy_step_wood_d");
            AssertNames(c.Breaths, "sfx_enemy_breath_a", "sfx_enemy_breath_b");
            AssertNames(c.Armors, "sfx_enemy_armor_a", "sfx_enemy_armor_b");
            Assert.AreEqual(-10f, c.StepVolumeDb);
            Assert.AreEqual(-12f, c.BreathVolumeDb);
            Assert.AreEqual(-12f, c.ArmorVolumeDb);
            EnemyPresenceSettings s = c.ToSettings();
            Assert.AreEqual(0.9f, s.StepDistance);
            Assert.AreEqual(1.5f, s.IdleMinSeconds);
            Assert.AreEqual(3f, s.IdleMaxSeconds);
            Assert.AreEqual(14f, s.AudibleDistance);
            Assert.AreEqual(12f, s.FadeStartDistance);
            Assert.AreEqual(0.04f, s.PitchVariation);
            Assert.AreEqual((4, 4, 2, 2), (s.StoneVariants, s.WoodVariants, s.BreathVariants, s.ArmorVariants));
        }

        [Test]
        public void ClipOf_FollowsKindSurfaceAndVariant()
        {
            var c = AssetDatabase.LoadAssetAtPath<EnemyPresenceConfig>(PRESENCE);
            Assert.AreEqual("sfx_enemy_step_wood_c", c.ClipOf(new PresenceCue(PresenceKind.Step, PresenceSurface.Wood, 2, 1f)).name);
            Assert.AreEqual("sfx_enemy_step_stone_d", c.ClipOf(new PresenceCue(PresenceKind.Step, PresenceSurface.Stone, 3, 1f)).name);
            Assert.AreEqual("sfx_enemy_breath_b", c.ClipOf(new PresenceCue(PresenceKind.Breath, PresenceSurface.Stone, 1, 1f)).name);
            Assert.AreEqual("sfx_enemy_armor_a", c.ClipOf(new PresenceCue(PresenceKind.Armor, PresenceSurface.Stone, 0, 1f)).name);
            Assert.IsNull(c.ClipOf(new PresenceCue(PresenceKind.Breath, PresenceSurface.Stone, 5, 1f)));
        }

        [TestCase("Assets/_Project/Scenes/Area1.unity", true)]
        [TestCase("Assets/_Project/Scenes/Sandbox/AiSandbox.unity", true)]
        [TestCase("Assets/_Project/Scenes/Sandbox/DreamLoopSandbox.unity", true)]
        [TestCase("Assets/_Project/Scenes/Prologue.unity", false)]
        public void Enemies_HavePresence_ExceptInThePrologue(string path, bool expected)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            try
            {
                RhythmEnemy[] enemies = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RhythmEnemy>(true)).ToArray();
                Assert.IsNotEmpty(enemies, path);
                var config = AssetDatabase.LoadAssetAtPath<EnemyPresenceConfig>(PRESENCE);
                foreach (RhythmEnemy e in enemies)
                {
                    var presence = e.GetComponent<EnemyPresenceAudio>();
                    if (!expected) { Assert.IsNull(presence, $"{path}: {e.name}"); continue; }
                    Assert.IsNotNull(presence, $"{path}: {e.name}");
                    var so = new SerializedObject(presence);
                    Assert.AreSame(e, so.FindProperty("enemy").objectReferenceValue, $"{path}: {e.name} enemy");
                    Assert.AreSame(config, so.FindProperty("config").objectReferenceValue, $"{path}: {e.name} config");
                }
            }
            finally { EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); }
        }

        [Test]
        public void Mixer_HasTellsAndEffectsUnderCombat_AndALowpassOnEveryMuffledGroup()
        {
            string yaml = File.ReadAllText(MIXER);
            foreach (string name in new[] { "Tells", "Effects" })
                StringAssert.Contains("m_Name: " + name, yaml);

            // Each muffled group has a Lowpass Simple whose cutoff is exposed; the Tells group has only its attenuation.
            string[] parameters = { "MusicLowpass", "AmbienceLowpass", "TextSoundsLowpass", "EffectsLowpass" };
            CollectionAssert.AreEqual(parameters, parameters.Where(p => Regex.IsMatch(yaml, @"name: " + p + @"\s")).ToArray());
            foreach (string p in parameters)
            {
                string guid = Regex.Match(yaml, @"- guid: (\w+)\s+name: " + p + @"\s").Groups[1].Value;
                Match effect = Regex.Match(yaml, @"m_EffectName: Lowpass Simple\s+m_MixLevel: \w+\s+m_Parameters:\s+- m_ParameterName: Cutoff freq\s+m_GUID: " + guid);
                Assert.IsTrue(effect.Success, p + " is not the cutoff of a Lowpass Simple");
                Assert.IsTrue(Regex.IsMatch(yaml, guid + @": 22000"), p + " does not start open (22 kHz)");
            }
            Assert.AreEqual(4, Regex.Matches(yaml, "m_EffectName: Lowpass Simple").Count, "no low-pass on Tells, Combat, Master");
            Match tells = Regex.Match(yaml, @"m_Name: Tells\s+m_AudioMixer:.*?m_Effects:(.*?)m_UserColorIndex", RegexOptions.Singleline);
            Assert.IsTrue(tells.Success);
            Assert.AreEqual(1, Regex.Matches(tells.Groups[1].Value, "fileID").Count, "Tells keeps only its attenuation");
            Match combat = Regex.Match(yaml, @"m_Name: Combat\s+m_AudioMixer:.*?m_Children:(.*?)m_Volume", RegexOptions.Singleline);
            Assert.AreEqual(2, Regex.Matches(combat.Groups[1].Value, "fileID").Count, "Combat has Tells and Effects under it");
        }

        [Test]
        public void MuffleParameters_AreTheFourExposedCutoffs()
        {
            string yaml = File.ReadAllText(MIXER);
            Assert.AreEqual(4, Sightless.Settings.MixerParameters.MuffleCutoffs.Length);
            foreach (string p in Sightless.Settings.MixerParameters.MuffleCutoffs)
                Assert.IsTrue(Regex.IsMatch(yaml, @"name: " + p + @"\s"), p);
        }

        [Test]
        public void RoutesToTellsAndEffects_ResolveWithTheConfig()
        {
            Assert.AreEqual("Tells", Sightless.Settings.AudioRoutes.Tells.name);
            Assert.AreEqual("Effects", Sightless.Settings.AudioRoutes.Effects.name);
            Assert.AreNotSame(Sightless.Settings.AudioRoutes.Tells, Sightless.Settings.AudioRoutes.Effects);
        }

        [Test]
        public void CombatConfig_HasTheMuffleOfGdd35()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<CombatAudioConfig>("Assets/_Project/Data/Attacks/CombatAudioConfig.asset");
            HitMuffleSettings m = cfg.Muffle;
            Assert.AreEqual(0.3f, m.TotalSeconds);
            Assert.AreEqual(0.03f, m.DropSeconds);
            Assert.AreEqual(0.1f, m.ReleaseSeconds);
            Assert.AreEqual(700f, m.MuffledHz);
        }

        [TestCase("sfx_hit_taken_ph"), TestCase("sfx_strike_connect_ph"), TestCase("sfx_strike_guarded_ph"), TestCase("sfx_calib_bell_ph"),
         TestCase("sfx_calib_tick_ph"), TestCase("sfx_calib_countin_ph"), TestCase("sfx_prologue_flute_ph"), TestCase("sfx_elder_fall_ph"),
         TestCase("sfx_saber_tell1_n2_ph"), TestCase("sfx_saber_tell1_n3_ph"), TestCase("sfx_spear_tell1_n1_ph"),
         TestCase("sfx_spear_tell1_n2_ph"), TestCase("sfx_darts_tell1_n2_ph"), TestCase("sfx_darts_tell1_n3_ph")]
        public void ReplacedPlaceholder_IsGone(string name)
        {
            Assert.IsFalse(File.Exists($"Assets/_Project/Audio/SFX/_placeholder/{name}.wav"), name);
        }

        [Test]
        public void PrologueDirector_PlaysTheRealHitFluteAndElderFall()
        {
            var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Prologue.unity", OpenSceneMode.Single);
            try
            {
                var director = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Sightless.Prologue.PrologueDirector>(true)).Single();
                var so = new SerializedObject(director);
                Assert.AreEqual("sfx_hit_a", so.FindProperty("sounds.hitTaken").objectReferenceValue.name);
                Assert.AreEqual("sfx_prologue_flute", so.FindProperty("sounds.flute").objectReferenceValue.name);
                Assert.AreEqual("sfx_elder_fall", so.FindProperty("sounds.elderFall").objectReferenceValue.name);
            }
            finally { EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); }
        }

        [Test]
        public void IsOneWay_IsTrueOnlyForAPlatformEffectorWithUseOneWay()
        {
            var plain = new GameObject("floor", typeof(BoxCollider2D));
            var platform = new GameObject("platform", typeof(BoxCollider2D), typeof(PlatformEffector2D));
            var twoWay = new GameObject("twoWay", typeof(BoxCollider2D), typeof(PlatformEffector2D));
            try
            {
                platform.GetComponent<PlatformEffector2D>().useOneWay = true;
                twoWay.GetComponent<PlatformEffector2D>().useOneWay = false;
                Assert.IsFalse(EnemyPresenceAudio.IsOneWay(plain.GetComponent<Collider2D>()));
                Assert.IsTrue(EnemyPresenceAudio.IsOneWay(platform.GetComponent<Collider2D>()));
                Assert.IsFalse(EnemyPresenceAudio.IsOneWay(twoWay.GetComponent<Collider2D>()));
                Assert.IsFalse(EnemyPresenceAudio.IsOneWay(null));
            }
            finally
            {
                Object.DestroyImmediate(plain);
                Object.DestroyImmediate(platform);
                Object.DestroyImmediate(twoWay);
            }
        }
    }
}
