using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Sightless.Dialogue;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.Dialogue
{
    /// <summary>
    /// DEV-06 playtest fix: "Text sounds" defaults to 0.2 (set by ear 10/12; higher levels covered the tells), and blip
    /// volume = Text sounds × the speaker's volume.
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

        [Test]
        public void NewConfig_TextSoundsIsTwentyPercent()
        {
            Assert.AreEqual(0.2f, New<DialogueConfig>().TextSoundsVolume, 1e-6f);
        }

        [Test]
        public void BlipVolume_IsTextSoundsTimesSpeakerVolume()
        {
            // Arrange
            var go = new GameObject("Blips");
            _objects.Add(go);
            var blips = go.AddComponent<TextBlipPlayer>();
            var so = new SerializedObject(blips);
            so.FindProperty("config").objectReferenceValue = New<DialogueConfig>();
            so.ApplyModifiedPropertiesWithoutUndo();
            typeof(TextBlipPlayer).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(blips, null);

            // Act
            Assert.IsTrue(blips.Play(Speaker(0.8f)));

            // Assert
            Assert.AreEqual(0.2f * 0.8f, blips.LastVolume, 1e-6f);
        }
    }
}
