using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.Prologue
{
    /// <summary>Checks the Prologue clips and their tracker entries.</summary>
    public class PrologueSoundAssetTests
    {
        private const string TRACKER = "docs/audio/sfx-tracker.csv";
        private const float MAX_SECONDS = 3f;

        private const string REAL_DIR = "Assets/_Project/Audio/SFX/";

        [TestCase("sfx_prologue_bell")]
        [TestCase("sfx_beam_crack")]
        [TestCase("sfx_beam_fall")]
        public void Cue_IsAShortMonoClip(string name)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(REAL_DIR + name + ".wav");

            Assert.IsNotNull(clip, name);
            Assert.AreEqual(1, clip.channels, "mono");
            Assert.Greater(clip.length, 0.1f);
            Assert.LessOrEqual(clip.length, MAX_SECONDS);
        }

        [TestCase("A108", "sfx_prologue_bell")]
        [TestCase("A109", "sfx_beam_crack")]
        [TestCase("A110", "sfx_beam_fall")]
        [TestCase("A111", "sfx_prologue_flute")] // AUD-04: the real clips
        [TestCase("A112", "sfx_elder_fall")]
        public void Tracker_HasARowNamingTheClip(string id, string clipName)
        {
            string[] lines = File.ReadAllLines(Path.Combine(Directory.GetCurrentDirectory(), TRACKER));

            string row = System.Array.Find(lines, l => l.StartsWith(id + ","));

            Assert.IsNotNull(row, id);
            StringAssert.Contains(clipName, row);
        }
    }
}
