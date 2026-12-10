using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Sightless.Dialogue;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.Dialogue
{
    /// <summary>
    /// DEV-06 playtest fix: "Text sounds" defaults to 0.3 (the blips were louder than the tells at 1.0, still a little at 0.4);
    /// F10 in the sandbox steps 40% → 30% → 20% → 100% at run time without touching the asset; blip volume = Text sounds × the speaker's volume.
    /// </summary>
    public class TextSoundsLevelTests
    {
        private readonly List<Object> _objects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _objects) Object.DestroyImmediate(o);
            _objects.Clear();
        }

        private T New<T>() where T : ScriptableObject
        {
            var o = ScriptableObject.CreateInstance<T>();
            _objects.Add(o);
            return o;
        }

        private static void Assign(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Call(object target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                .Invoke(target, null);

        private DialogueSpeaker Speaker(float volume)
        {
            var speaker = New<DialogueSpeaker>();
            var clip = AudioClip.Create("blip", 441, 1, 44100, false);
            _objects.Add(clip);
            var so = new SerializedObject(speaker);
            so.FindProperty("blipClips").arraySize = 1;
            so.FindProperty("blipClips").GetArrayElementAtIndex(0).objectReferenceValue = clip;
            so.FindProperty("basePitch").floatValue = 1f;
            so.FindProperty("volume").floatValue = volume;
            so.ApplyModifiedPropertiesWithoutUndo();
            return speaker;
        }

        private TextBlipPlayer Blips(DialogueConfig config)
        {
            var go = new GameObject("Blips");
            _objects.Add(go);
            var blips = go.AddComponent<TextBlipPlayer>();
            Assign(blips, "config", config);
            Call(blips, "Awake");
            return blips;
        }

        [Test]
        public void NewConfig_TextSoundsIsThirtyPercent()
        {
            Assert.AreEqual(0.3f, New<DialogueConfig>().TextSoundsVolume, 1e-6f);
        }

        [TestCase(0.4f, 0.3f)]
        [TestCase(0.3f, 0.2f)]
        [TestCase(0.2f, 1.0f)]
        [TestCase(1.0f, 0.4f)]
        public void NextLevel_FollowsTheRound(float current, float expected)
        {
            Assert.AreEqual(expected, DialogueSandboxKeys.NextTextSoundsLevel(current), 1e-6f);
        }

        [Test]
        public void NextLevel_FourPresses_BackWhereItStarted()
        {
            float level = DialogueConfig.DEFAULT_TEXT_SOUNDS_VOLUME;
            for (int i = 0; i < 4; i++) level = DialogueSandboxKeys.NextTextSoundsLevel(level);
            Assert.AreEqual(DialogueConfig.DEFAULT_TEXT_SOUNDS_VOLUME, level, 1e-6f);
        }

        [Test]
        public void NextLevel_NotInTheRound_GoesToForty()
        {
            Assert.AreEqual(0.4f, DialogueSandboxKeys.NextTextSoundsLevel(0.73f), 1e-6f);
        }

        [Test]
        public void Label_ShowsPercent()
        {
            Assert.AreEqual("Text sounds 30%", DialogueSandboxKeys.TextSoundsLabel(0.3f));
            Assert.AreEqual("Text sounds 100%", DialogueSandboxKeys.TextSoundsLabel(1f));
        }

        [Test]
        public void BlipVolume_IsTextSoundsTimesSpeakerVolume()
        {
            TextBlipPlayer blips = Blips(New<DialogueConfig>());

            Assert.IsTrue(blips.Play(Speaker(0.8f)));

            Assert.AreEqual(0.3f * 0.8f, blips.LastVolume, 1e-6f);
        }

        [Test]
        public void CycleTextSounds_ChangesBlipVolume_NotTheAsset()
        {
            var config = New<DialogueConfig>();
            TextBlipPlayer blips = Blips(config);
            var go = new GameObject("Keys");
            _objects.Add(go);
            var keys = go.AddComponent<DialogueSandboxKeys>();
            Assign(keys, "blips", blips);

            keys.CycleTextSounds();
            blips.Play(Speaker(1f));

            Assert.AreEqual(0.2f, blips.TextSoundsVolume, 1e-6f, "30% → 20%");
            Assert.AreEqual(0.2f, blips.LastVolume, 1e-6f);
            Assert.AreEqual(0.3f, config.TextSoundsVolume, 1e-6f, "the config keeps its value");
        }
    }
}
