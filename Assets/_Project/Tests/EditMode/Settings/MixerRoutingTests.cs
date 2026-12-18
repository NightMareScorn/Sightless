using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Sightless.Audio;
using Sightless.Dialogue;
using Sightless.Settings;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;

namespace Sightless.Tests.Settings
{
    /// <summary>DEV-11 section 1: the mixer, its exposed parameters and where every kind of source is routed.</summary>
    public sealed class MixerRoutingTests
    {
        [Test]
        public void Config_HasTheMixerAndAllFiveGroups_UnderMaster()
        {
            SightlessMixerConfig config = AudioRoutes.Config;
            Assert.IsNotNull(config, "Resources/SightlessMixerConfig.asset");
            Assert.IsNotNull(config.Mixer);
            foreach (VolumeGroup g in System.Enum.GetValues(typeof(VolumeGroup)))
            {
                AudioMixerGroup group = config.Group(g);
                Assert.IsNotNull(group, g.ToString());
                Assert.AreEqual(g.ToString(), group.name);
                Assert.AreSame(config.Mixer, group.audioMixer);
            }
        }

        [Test]
        public void EveryGroup_HasItsVolumeExposed()
        {
            // The mixer is not instantiated without an audio device (batchmode), so SetFloat cannot tell: read the asset.
            string yaml = System.IO.File.ReadAllText("Assets/_Project/Audio/SightlessMixer.mixer");
            foreach (VolumeGroup g in System.Enum.GetValues(typeof(VolumeGroup)))
            {
                string name = MixerParameters.Of(g);
                Match exposed = Regex.Match(yaml, @"- guid: (\w+)\s+name: " + name + @"\s");
                Assert.IsTrue(exposed.Success, name + " is not exposed");
                Match group = Regex.Match(yaml, @"m_Name: " + g + @"\s+m_AudioMixer:.*?m_Volume: (\w+)", RegexOptions.Singleline);
                Assert.IsTrue(group.Success, g + " group");
                Assert.AreEqual(group.Groups[1].Value, exposed.Groups[1].Value, name + " exposes another parameter");
            }
        }

        [Test]
        public void Apply_WritesTheDbOfEveryBar()
        {
            var settings = new GameSettings(new MemorySettingsStorage());
            settings.SetVolume(VolumeGroup.Combat, 50);
            settings.SetVolume(VolumeGroup.Music, 0);
            var written = new System.Collections.Generic.Dictionary<string, float>();
            MixerVolumeApplier.Apply(settings, (n, db) => { written[n] = db; return true; });
            Assert.AreEqual(5, written.Count);
            Assert.AreEqual(-6.02f, written["CombatVol"], 0.01f);
            Assert.AreEqual(-80f, written["MusicVol"], 0.01f);
            Assert.AreEqual(0f, written["MasterVol"], 0.01f);
        }

        [Test]
        public void SchedulerVoices_GoToEffects_AndTellsToTells()
        {
            var go = new GameObject("scheduler");
            try
            {
                var scheduler = go.AddComponent<AudioCueScheduler>();
                AudioClip clip = AudioClip.Create("c", 4410, 1, 44100, false);
                scheduler.PlayNow(clip, CueMix.Center);
                AudioSource[] voices = go.GetComponentsInChildren<AudioSource>();
                Assert.IsNotEmpty(voices);
                Assert.That(voices.All(v => v.outputAudioMixerGroup == AudioRoutes.Effects));
                Assert.AreEqual("Effects", AudioRoutes.Effects.name);
                Assert.AreEqual("Tells", AudioRoutes.Tells.name);

                scheduler.PlayNow(clip, CueMix.Center, CueRoute.Tells);
                scheduler.PlayNow(clip, CueMix.Center, CueRoute.Tells);
                voices = go.GetComponentsInChildren<AudioSource>();
                Assert.AreEqual(2, voices.Count(v => v.outputAudioMixerGroup == AudioRoutes.Tells), "a tell takes a voice and routes it to Tells");
                scheduler.PlayNow(clip, CueMix.Center);
                Assert.AreEqual(2, voices.Count(v => v.outputAudioMixerGroup == AudioRoutes.Tells), "a later effect does not change a busy tell");
                Object.DestroyImmediate(clip);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void BlipVoices_GoToTextSounds()
        {
            var go = new GameObject("blips");
            try
            {
                var blips = go.AddComponent<TextBlipPlayer>();
                blips.SetSeed(1);
                var voices = go.GetComponentsInChildren<AudioSource>();
                if (voices.Length == 0)
                {
                    typeof(TextBlipPlayer).GetMethod("EnsurePool", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                        .Invoke(blips, null);
                    voices = go.GetComponentsInChildren<AudioSource>();
                }
                Assert.IsNotEmpty(voices);
                Assert.That(voices.All(v => v.outputAudioMixerGroup == AudioRoutes.TextSounds));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [TestCase("Assets/_Project/Scenes/Prologue.unity")]
        [TestCase("Assets/_Project/Scenes/Area1.unity")]
        [TestCase("Assets/_Project/Scenes/Sandbox/CombatSandbox.unity")]
        [TestCase("Assets/_Project/Scenes/Sandbox/DreamLoopSandbox.unity")]
        [TestCase("Assets/_Project/Scenes/Sandbox/AiSandbox.unity")]
        public void EverySourceInTheScene_HasAMixerGroup_AndLoopsAreAmbience(string path)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            try
            {
                var sources = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<AudioSource>(true)).ToArray();
                foreach (AudioSource s in sources)
                {
                    Assert.IsNotNull(s.outputAudioMixerGroup, $"{path}: {s.name} plays outside the mixer");
                    bool ambience = s.clip != null && s.clip.name.StartsWith("amb_");
                    // AUD-04: loops in Ambience, every other source in Effects (the hit muffles it); only tells skip the muffle.
                    Assert.AreEqual(ambience ? "Ambience" : "Effects", s.outputAudioMixerGroup.name, $"{path}: {s.name}");
                }
                foreach (TextBlipPlayer s in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<TextBlipPlayer>(true)))
                    Assert.IsNotNull(new UnityEditor.SerializedObject(s).FindProperty("output").objectReferenceValue, $"{path}: blip output");
            }
            finally { EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); }
        }
    }
}
