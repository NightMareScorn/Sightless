using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.Player
{
    /// <summary>
    /// ART-05 fix: the Disciple clips built by PlayerAnimatorBuilder key each frame once (no closing key), so a clip of n
    /// frames is exactly n / fps long and its last frame is not shown twice (the 6-frame idle loop was 7 frames long).
    /// </summary>
    public class DiscipleAnimatorTests
    {
        private const string DIR = "Assets/_Project/Art/Characters/Disciple/Animations";

        [TestCase("anim_disciple_idle", 6), TestCase("anim_disciple_run", 8), TestCase("anim_disciple_jump_rise", 2),
         TestCase("anim_disciple_jump_apex", 1), TestCase("anim_disciple_jump_fall", 2), TestCase("anim_disciple_land", 2)]
        public void Clip_IsExactlyItsFramesLong(string clipName, int frames)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{DIR}/{clipName}.anim");
            Assert.IsNotNull(clip, clipName);
            EditorCurveBinding binding = AnimationUtility.GetObjectReferenceCurveBindings(clip).Single();
            ObjectReferenceKeyframe[] keys = AnimationUtility.GetObjectReferenceCurve(clip, binding);

            Assert.AreEqual(frames, keys.Length, "one key per frame");
            Assert.AreEqual(frames, keys.Select(k => k.value).Distinct().Count(), "every key a different frame");
            for (int k = 0; k < keys.Length; k++)
                Assert.AreEqual(k / clip.frameRate, keys[k].time, 1e-4f, $"frame {k} at k / fps");
            Assert.AreEqual(frames / clip.frameRate, clip.length, 1e-4f, "n frames long");
        }
    }
}
