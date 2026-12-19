using System;
using System.Linq;
using NUnit.Framework;
using Sightless.Enemies;
using Sightless.Prologue;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Sightless.Tests.World
{
    /// <summary>
    /// ART-05: the controllers built by NpcAnimatorBuilder. Each has an int <c>State</c> parameter, one state per enum value
    /// (ElderAnim / EnemyAnim, Master Idle + Talk) with its clip, an instant Any State transition into it on State == index,
    /// and each clip keys every frame of its sheet once on SpriteRenderer.m_Sprite, n / fps long (frame k at k / n), looping
    /// as specified.
    /// </summary>
    public class NpcAnimatorTests
    {
        private const string CHR = "Assets/_Project/Art/Characters";
        private const string ENM = "Assets/_Project/Art/Enemies";
        private static readonly int[] ENEMY_FRAMES = { 4, 6, 3, 3, 2, 2, 3, 5 };
        private static readonly bool[] ENEMY_LOOPS = { true, true, false, false, false, false, false, false };

        private static void AssertController(string controllerPath, string[] states, int[] frames, bool[] loops)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            Assert.IsNotNull(controller, controllerPath);
            Assert.IsTrue(controller.parameters.Any(p => p.name == "State" && p.type == AnimatorControllerParameterType.Int),
                $"{controllerPath}: State parameter");
            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            Assert.AreEqual(states.Length, sm.states.Length, $"{controllerPath}: state count");
            Assert.AreEqual(states[0], sm.defaultState.name, $"{controllerPath}: default");
            for (int i = 0; i < states.Length; i++)
            {
                AnimatorState state = sm.states.Single(s => s.state.name == states[i]).state;
                var clip = state.motion as AnimationClip;
                Assert.IsNotNull(clip, $"{states[i]} clip");
                EditorCurveBinding binding = AnimationUtility.GetObjectReferenceCurveBindings(clip).Single();
                Assert.AreEqual("m_Sprite", binding.propertyName);
                ObjectReferenceKeyframe[] keys = AnimationUtility.GetObjectReferenceCurve(clip, binding);
                Assert.AreEqual(frames[i], keys.Length, $"{states[i]}: one key per frame");
                for (int k = 0; k < keys.Length; k++)
                    Assert.AreEqual(k / clip.frameRate, keys[k].time, 1e-4f, $"{states[i]}: frame {k} at k / fps");
                Assert.AreEqual(frames[i], keys.Select(k => k.value).Distinct().Count(), $"{states[i]}: distinct frames");
                Assert.AreEqual(frames[i], Mathf.RoundToInt(clip.length * clip.frameRate), $"{states[i]}: length");
                Assert.AreEqual(loops[i], AnimationUtility.GetAnimationClipSettings(clip).loopTime, $"{states[i]} loop");

                AnimatorStateTransition t = sm.anyStateTransitions.Single(x => x.destinationState == state);
                Assert.IsFalse(t.hasExitTime, $"{states[i]}: no exit time");
                Assert.AreEqual(0f, t.duration, $"{states[i]}: instant");
                Assert.AreEqual(AnimatorConditionMode.Equals, t.conditions.Single().mode);
                Assert.AreEqual(i, (int)t.conditions.Single().threshold, $"{states[i]}: State == {i}");
            }
        }

        [Test]
        public void ElderController_HasEveryStateWithItsFrames()
        {
            AssertController($"{CHR}/Elder/Elder.controller", Enum.GetNames(typeof(ElderAnim)), new[] { 4, 2, 6, 2, 4, 6 },
                new[] { true, true, true, false, false, false });
        }

        [Test]
        public void MasterController_HasIdleAndTalk()
        {
            AssertController($"{CHR}/Master/Master.controller", new[] { "Idle", "Talk" }, new[] { 4, 2 },
                new[] { true, true });
        }

        private const string GK = "Assets/_Project/Art/Bosses/Gatekeeper";
        private static readonly int[] GATEKEEPER_FRAMES = { 4, 4, 1, 1, 2, 3, 3, 2, 3, 3, 4 };

        [Test]
        public void GatekeeperController_HasEveryStateWithItsFrames()
        {
            var loops = new bool[GATEKEEPER_FRAMES.Length];
            loops[(int)GatekeeperAnim.Idle] = true;
            loops[(int)GatekeeperAnim.Walk] = true;
            AssertController($"{GK}/Gatekeeper.controller", Enum.GetNames(typeof(GatekeeperAnim)), GATEKEEPER_FRAMES, loops);
        }

        [Test]
        public void GatekeeperSheets_SliceInto96PxFramesWithBottomCenterPivot()
        {
            string[] names = Enum.GetNames(typeof(GatekeeperAnim));
            for (int i = 0; i < names.Length; i++)
            {
                string path = $"{GK}/boss_gatekeeper_{names[i].ToLowerInvariant()}.png";
                Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
                Assert.AreEqual(GATEKEEPER_FRAMES[i], sprites.Length, $"{path}: slice count");
                foreach (Sprite s in sprites)
                {
                    Assert.AreEqual(96f, s.rect.width, $"{s.name}: width");
                    Assert.AreEqual(96f, s.rect.height, $"{s.name}: height");
                    Assert.AreEqual(0.5f, s.pivot.x / s.rect.width, 1e-4f, $"{s.name}: pivot x");
                    Assert.AreEqual(0f, s.pivot.y, 1e-4f, $"{s.name}: pivot y (bottom)");
                }
            }
        }

        [TestCase("Saber"), TestCase("Spear"), TestCase("Dart")]
        public void EnemyController_HasEveryStateWithItsFrames(string name)
        {
            AssertController($"{ENM}/{name}/{name}.controller", Enum.GetNames(typeof(EnemyAnim)), ENEMY_FRAMES, ENEMY_LOOPS);
        }
    }
}
