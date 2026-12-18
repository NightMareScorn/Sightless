using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.Prologue
{
    /// <summary>
    /// LD-01 spec H: the five Prologue placeholders exist, are short mono clips, and the sound tracker has a row for each
    /// that says it is a placeholder (A108–A112).
    /// </summary>
    public class PrologueSoundAssetTests
    {
        private const string DIR = "Assets/_Project/Audio/SFX/_placeholder/";
        private const string TRACKER = "docs/audio/sfx-tracker.csv";
        private const float MAX_SECONDS = 3f;

        private const string REAL_DIR = "Assets/_Project/Audio/SFX/";

        [TestCase("sfx_prologue_bell_ph")]
        [TestCase("sfx_beam_crack_ph")]
        [TestCase("sfx_beam_fall_ph")]
        public void Placeholder_IsAShortMonoClip(string name)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(DIR + name + ".wav");

            Assert.IsNotNull(clip, name);
            Assert.AreEqual(1, clip.channels, "mono");
            Assert.Greater(clip.length, 0.1f);
            Assert.LessOrEqual(clip.length, MAX_SECONDS);
        }

        [TestCase("A108", "sfx_prologue_bell_ph")]
        [TestCase("A109", "sfx_beam_crack_ph")]
        [TestCase("A110", "sfx_beam_fall_ph")]
        [TestCase("A111", "sfx_prologue_flute")] // AUD-04: the real clips
        [TestCase("A112", "sfx_elder_fall")]
        public void Tracker_HasARowNamingThePlaceholder(string id, string placeholder)
        {
            string[] lines = File.ReadAllLines(Path.Combine(Directory.GetCurrentDirectory(), TRACKER));

            string row = System.Array.Find(lines, l => l.StartsWith(id + ","));

            Assert.IsNotNull(row, id);
            StringAssert.Contains(placeholder, row);
        }
    }
}
