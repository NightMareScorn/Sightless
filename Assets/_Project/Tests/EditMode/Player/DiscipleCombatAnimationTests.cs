using System.Linq;
using NUnit.Framework;
using Sightless.Combat;
using Sightless.Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Sightless.Tests.Player
{
    /// <summary>ART-14: which combat clip plays, how long each frame shows, and that the built clips and controller match.</summary>
    public class DiscipleCombatAnimationTests
    {
        private const string DIR = "Assets/_Project/Art/Characters/Disciple";
        private static readonly StrikeFrameData Gdd = StrikeFrameData.GddDefault;

        // ---------- selector ----------

        private static DiscipleActionInput Everything() => new DiscipleActionInput
        {
            Dead = true, Hurt = true, StrikePhase = StrikePhase.Active, StrikeKind = StrikeKind.Counter,
            ParrySuccess = true, ParryStance = true, Healing = true, Rolling = true,
        };

        [Test]
        public void Select_FollowsThePriorityOrder()
        {
            DiscipleActionInput s = Everything();
            Assert.AreEqual(DiscipleAction.Death, DiscipleActionSelector.Select(s));
            s.Dead = false;
            Assert.AreEqual(DiscipleAction.Hurt, DiscipleActionSelector.Select(s));
            s.Hurt = false;
            Assert.AreEqual(DiscipleAction.Counter, DiscipleActionSelector.Select(s));
            s.StrikePhase = StrikePhase.Idle;
            Assert.AreEqual(DiscipleAction.ParrySuccess, DiscipleActionSelector.Select(s));
            s.ParrySuccess = false;
            Assert.AreEqual(DiscipleAction.ParryStance, DiscipleActionSelector.Select(s));
            s.ParryStance = false;
            Assert.AreEqual(DiscipleAction.Heal, DiscipleActionSelector.Select(s));
            s.Healing = false;
            Assert.AreEqual(DiscipleAction.Roll, DiscipleActionSelector.Select(s));
            s.Rolling = false;
            Assert.AreEqual(DiscipleAction.None, DiscipleActionSelector.Select(s));
        }

        [TestCase(StrikeKind.Combo, 0, DiscipleAction.Strike1), TestCase(StrikeKind.Combo, 1, DiscipleAction.Strike2),
         TestCase(StrikeKind.Combo, 2, DiscipleAction.Strike3), TestCase(StrikeKind.Air, -1, DiscipleAction.Strike1),
         TestCase(StrikeKind.Counter, -1, DiscipleAction.Counter)]
        public void ForStrike_PicksTheClipOfTheMove(StrikeKind kind, int comboIndex, DiscipleAction expected) =>
            Assert.AreEqual(expected, DiscipleActionSelector.ForStrike(kind, comboIndex));

        [Test]
        public void Select_StrikeEndsWhenThePhaseGoesIdle_WalkingCancelHandsBackToLocomotion()
        {
            var s = new DiscipleActionInput { StrikePhase = StrikePhase.Recovery, StrikeKind = StrikeKind.Combo, ComboIndex = 1 };
            Assert.AreEqual(DiscipleAction.Strike2, DiscipleActionSelector.Select(s));
            s.StrikePhase = StrikePhase.Idle; // CancelRecoveryByMove
            Assert.AreEqual(DiscipleAction.None, DiscipleActionSelector.Select(s));
        }

        // ---------- frame times ----------

        private static double[] Frames(DiscipleAction a, double roll = 0.3, double heal = 0.4) =>
            DiscipleClipTimings.FrameSeconds(a, Gdd, roll, heal);

        private static void AssertFrames(double[] expectedFrames60, double[] actual)
        {
            Assert.AreEqual(expectedFrames60.Length, actual.Length);
            for (int i = 0; i < actual.Length; i++) Assert.AreEqual(expectedFrames60[i] / 60.0, actual[i], 1e-9, $"frame {i}");
        }

        [Test]
        public void StrikeClips_FollowTheFrameData()
        {
            AssertFrames(new double[] { 4, 3, 10 }, Frames(DiscipleAction.Strike1));
            AssertFrames(new double[] { 5, 3, 12 }, Frames(DiscipleAction.Strike2));
            AssertFrames(new double[] { 4, 3, 4, 20 }, Frames(DiscipleAction.Strike3));
            AssertFrames(new double[] { 3, 5, 7, 7 }, Frames(DiscipleAction.Counter));
        }

        [Test]
        public void StrikeClips_LastAsLongAsTheMove()
        {
            Assert.AreEqual(Gdd.Seconds(Gdd.Combo(2).TotalFrames), DiscipleClipTimings.Total(Frames(DiscipleAction.Strike3)), 1e-9);
            Assert.AreEqual(Gdd.Seconds(Gdd.Counter.TotalFrames), DiscipleClipTimings.Total(Frames(DiscipleAction.Counter)), 1e-9);
        }

        [Test]
        public void RollAndHeal_SpreadOverTheirGameplayTime()
        {
            Assert.AreEqual(4, Frames(DiscipleAction.Roll, roll: 0.4).Length);
            Assert.AreEqual(0.4, DiscipleClipTimings.Total(Frames(DiscipleAction.Roll, roll: 0.4)), 1e-9);
            Assert.AreEqual(0.3, DiscipleClipTimings.Total(Frames(DiscipleAction.Roll)), 1e-9);
            Assert.AreEqual(0.6, DiscipleClipTimings.Total(Frames(DiscipleAction.Heal, heal: 0.6)), 1e-9);
        }

        [Test]
        public void Reactions_UseFixedFrames()
        {
            foreach (DiscipleAction a in new[] { DiscipleAction.ParryStance, DiscipleAction.ParrySuccess, DiscipleAction.Hurt })
                Assert.AreEqual(new[] { 0.1, 0.1 }, Frames(a), a.ToString());
            Assert.AreEqual(new[] { 0.25, 0.25, 0.25 }, Frames(DiscipleAction.Death));
        }

        [Test]
        public void FrameCount_MatchesTheFrameTimes()
        {
            foreach (DiscipleAction a in System.Enum.GetValues(typeof(DiscipleAction)))
                Assert.AreEqual(DiscipleClipTimings.FrameCount(a), Frames(a).Length, a.ToString());
        }

        // ---------- built assets ----------

        private static AnimationClip Clip(string state) =>
            AssetDatabase.LoadAssetAtPath<AnimationClip>($"{DIR}/Animations/anim_disciple_{state}.anim");

        [TestCase(DiscipleAction.Strike1, "strike1"), TestCase(DiscipleAction.Strike2, "strike2"),
         TestCase(DiscipleAction.Strike3, "strike3"), TestCase(DiscipleAction.Counter, "counter"),
         TestCase(DiscipleAction.Roll, "roll"), TestCase(DiscipleAction.ParryStance, "parry_stance"),
         TestCase(DiscipleAction.ParrySuccess, "parry_success"), TestCase(DiscipleAction.Hurt, "hurt"),
         TestCase(DiscipleAction.Heal, "heal"), TestCase(DiscipleAction.Death, "death")]
        public void BuiltClip_ShowsEachFrameForItsTime_DoesNotLoop(DiscipleAction action, string clipName)
        {
            AnimationClip clip = Clip(clipName);
            Assert.IsNotNull(clip, clipName);
            Assert.IsFalse(clip.isLooping, "one-shot");

            var strike = AssetDatabase.LoadAssetAtPath<StrikeConfig>("Assets/_Project/Data/Config/StrikeConfig.asset");
            var movement = AssetDatabase.LoadAssetAtPath<PlayerMovementConfig>("Assets/_Project/Data/Config/PlayerMovementConfig.asset");
            var health = AssetDatabase.LoadAssetAtPath<PlayerHealthConfig>("Assets/_Project/Data/Config/PlayerHealthConfig.asset");
            double[] expected = DiscipleClipTimings.FrameSeconds(action, strike.ToFrameData(), movement.RollDuration,
                health.Tea.LockSeconds);

            EditorCurveBinding binding = AnimationUtility.GetObjectReferenceCurveBindings(clip).Single();
            ObjectReferenceKeyframe[] keys = AnimationUtility.GetObjectReferenceCurve(clip, binding);
            // The first keys are the frames; a final closing key (same sprite as the last frame) only sets the length.
            Assert.GreaterOrEqual(keys.Length, expected.Length);
            for (int i = 0; i < expected.Length; i++)
                Assert.AreEqual(DiscipleClipTimings.FrameStart(expected, i), keys[i].time, 1e-4f, $"frame {i} start");
            Assert.AreEqual(expected.Length, keys.Take(expected.Length).Select(k => k.value).Distinct().Count(), "every frame a different sprite");
            Assert.AreEqual(DiscipleClipTimings.Total(expected), clip.length, 1e-3f, "as long as its frames");
        }

        [Test]
        public void Controller_HasAnActionStateForEveryAction_ReachedFromAnyStateAndLeftWhenActionIsZero()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>($"{DIR}/Disciple.controller");
            Assert.IsNotNull(controller);
            Assert.IsTrue(controller.parameters.Any(p => p.name == PlayerAnimationDriver.ACTION && p.type == AnimatorControllerParameterType.Int));
            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            foreach (DiscipleAction a in System.Enum.GetValues(typeof(DiscipleAction)).Cast<DiscipleAction>().Where(a => a != DiscipleAction.None))
            {
                AnimatorState state = sm.states.Select(c => c.state).SingleOrDefault(s => s.name == DiscipleActionSelector.StateName(a));
                Assert.IsNotNull(state, a.ToString());
                Assert.IsTrue(sm.anyStateTransitions.Any(t => t.destinationState == state
                    && t.conditions.Any(c => c.parameter == PlayerAnimationDriver.ACTION && (int)c.threshold == (int)a)), $"{a} from Any State");
                Assert.IsTrue(state.transitions.Any(t => t.destinationState != null && t.destinationState.name == "Idle"
                    && t.conditions.Any(c => c.parameter == PlayerAnimationDriver.ACTION && (int)c.threshold == 0)), $"{a} back to Idle");
            }
        }

        [Test]
        public void Controller_AirPhaseTransitionsWaitForNoAction()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>($"{DIR}/Disciple.controller");
            foreach (string name in new[] { "JumpRise", "JumpApex", "JumpFall" })
            {
                AnimatorStateTransition t = controller.layers[0].stateMachine.anyStateTransitions
                    .Single(x => x.destinationState.name == name);
                Assert.IsTrue(t.conditions.Any(c => c.parameter == PlayerAnimationDriver.ACTION && (int)c.threshold == 0), name);
            }
        }

        [Test]
        public void SheetsAreSlicedInto64PixelFrames_BottomCentrePivot()
        {
            foreach (DiscipleAction a in System.Enum.GetValues(typeof(DiscipleAction)).Cast<DiscipleAction>().Where(a => a != DiscipleAction.None))
            {
                string path = SheetPath(a);
                Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
                Assert.AreEqual(DiscipleClipTimings.FrameCount(a), sprites.Length, path);
                foreach (Sprite sp in sprites)
                {
                    Assert.AreEqual(new Vector2(64, 64), sp.rect.size, sp.name);
                    Assert.AreEqual(new Vector2(0.5f, 0f), sp.pivot / sp.rect.size, sp.name);
                }
            }
        }

        private static string SheetPath(DiscipleAction a)
        {
            string snake = string.Concat(a.ToString().Select((ch, i) => i > 0 && char.IsUpper(ch) ? "_" + char.ToLowerInvariant(ch) : char.ToLowerInvariant(ch).ToString()));
            return $"{DIR}/chr_disciple_{snake}.png";
        }
    }
}
