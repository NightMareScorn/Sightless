using System;
using System.Linq;
using Sightless.Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Sightless.EditorTools
{
    /// <summary>
    /// ART-03: builds the Disciple's sprite AnimationClips and Disciple.controller from the
    /// sheets exported by tools/art/draw_disciple_locomotion.py. Existing assets are updated in
    /// place (GUIDs kept), so prefabs that reference the controller stay linked.
    /// Menu: Sightless → Build Disciple Animator.
    /// The clips animate SpriteRenderer.m_Sprite on the Animator's own GameObject, so put the
    /// Animator on the same object as the SpriteRenderer (the Player prefab's "Sprite" child).
    /// </summary>
    public static class PlayerAnimatorBuilder
    {
        private const string ART_DIR = "Assets/_Project/Art/Characters/Disciple";
        private const string CLIP_DIR = ART_DIR + "/Animations";
        private const string CONTROLLER_PATH = ART_DIR + "/Disciple.controller";

        /// <summary>Run is entered above this horizontal speed (u/s) and left below it.</summary>
        private const float RUN_THRESHOLD = 0.1f;

        private readonly struct ClipSpec
        {
            public readonly string State;
            public readonly string Sheet;
            public readonly float Fps;
            public readonly bool Loop;

            public ClipSpec(string state, string sheet, float fps, bool loop)
            {
                State = state;
                Sheet = sheet;
                Fps = fps;
                Loop = loop;
            }
        }

        // fps: art bible §8 (idle 8, run 12); jump loops 10; land 12 (2 frames ≈ 0.17 s).
        private static readonly ClipSpec[] CLIPS =
        {
            new ClipSpec("Idle", "chr_disciple_idle_loop", 8f, true),
            new ClipSpec("Run", "chr_disciple_run", 12f, true),
            new ClipSpec("JumpRise", "chr_disciple_jump_rise", 10f, true),
            new ClipSpec("JumpApex", "chr_disciple_jump_apex", 10f, true),
            new ClipSpec("JumpFall", "chr_disciple_jump_fall", 10f, true),
            new ClipSpec("Land", "chr_disciple_land", 12f, false),
        };

        /// <summary>Creates or updates the six clips and the controller.</summary>
        [MenuItem("Sightless/Build Disciple Animator")]
        public static void Build()
        {
            EnsureFolder(CLIP_DIR);
            var clips = CLIPS.ToDictionary(c => c.State, c => BuildClip(c));
            BuildController(clips);
            AssetDatabase.SaveAssets();
            Debug.Log($"[PlayerAnimatorBuilder] built {CONTROLLER_PATH} and {clips.Count} clips in {CLIP_DIR}");
        }

        /// <summary>Batchmode entry: <c>-executeMethod Sightless.EditorTools.PlayerAnimatorBuilder.BuildFromCommandLine</c>.</summary>
        public static void BuildFromCommandLine()
        {
            try
            {
                Build();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        private static AnimationClip BuildClip(ClipSpec spec)
        {
            string sheetPath = $"{ART_DIR}/{spec.Sheet}.png";
            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(sheetPath).OfType<Sprite>()
                .OrderBy(s => FrameIndex(s.name)).ToArray();
            if (sprites.Length == 0)
                throw new InvalidOperationException($"No sprites in {sheetPath}; run tools/art/draw_disciple_locomotion.py and reimport.");

            string clipPath = $"{CLIP_DIR}/anim_disciple_{ToSnake(spec.State)}.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            bool isNew = clip == null;
            if (isNew) clip = new AnimationClip();
            clip.ClearCurves();
            clip.frameRate = spec.Fps;

            // One key per frame, no closing key: Unity already gives a sprite clip one frame after its last key, so the
            // clip is n / fps long and every frame (the last one too) shows for 1 / fps. A closing key doubled the last
            // frame (ART-05 fix: the 6-frame idle loop was 7 frames long).
            var keys = new ObjectReferenceKeyframe[sprites.Length];
            for (int i = 0; i < sprites.Length; i++)
                keys[i] = new ObjectReferenceKeyframe { time = i / spec.Fps, value = sprites[i] };

            var binding = EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite");
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = spec.Loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            if (isNew) AssetDatabase.CreateAsset(clip, clipPath);
            else EditorUtility.SetDirty(clip);
            return clip;
        }

        private static void BuildController(System.Collections.Generic.Dictionary<string, AnimationClip> clips)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(CONTROLLER_PATH)
                             ?? AnimatorController.CreateAnimatorControllerAtPath(CONTROLLER_PATH);

            foreach (AnimatorControllerParameter p in controller.parameters) controller.RemoveParameter(p);
            controller.AddParameter(PlayerAnimationDriver.SPEED_X, AnimatorControllerParameterType.Float);
            controller.AddParameter(PlayerAnimationDriver.VELOCITY_Y, AnimatorControllerParameterType.Float);
            controller.AddParameter(PlayerAnimationDriver.AIR_PHASE, AnimatorControllerParameterType.Int);
            controller.AddParameter(PlayerAnimationDriver.GROUNDED, AnimatorControllerParameterType.Bool);
            controller.parameters = controller.parameters
                .Select(p => { if (p.name == PlayerAnimationDriver.GROUNDED) p.defaultBool = true; return p; }).ToArray();

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            foreach (ChildAnimatorState s in sm.states) sm.RemoveState(s.state);
            foreach (AnimatorStateTransition t in sm.anyStateTransitions) sm.RemoveAnyStateTransition(t);

            AnimatorState idle = AddState(sm, "Idle", clips["Idle"], new Vector3(300, 0));
            AnimatorState run = AddState(sm, "Run", clips["Run"], new Vector3(300, 120));
            AnimatorState rise = AddState(sm, "JumpRise", clips["JumpRise"], new Vector3(650, -60));
            AnimatorState apex = AddState(sm, "JumpApex", clips["JumpApex"], new Vector3(650, 40));
            AnimatorState fall = AddState(sm, "JumpFall", clips["JumpFall"], new Vector3(650, 140));
            AnimatorState land = AddState(sm, "Land", clips["Land"], new Vector3(300, 240));
            sm.defaultState = idle;

            // Ground locomotion.
            Instant(idle.AddTransition(run)).AddCondition(AnimatorConditionMode.Greater, RUN_THRESHOLD, PlayerAnimationDriver.SPEED_X);
            Instant(run.AddTransition(idle)).AddCondition(AnimatorConditionMode.Less, RUN_THRESHOLD, PlayerAnimationDriver.SPEED_X);

            // Airborne: Any State picks the phase (also covers walking off a ledge and the double jump).
            AirTransition(sm, rise, 1);
            AirTransition(sm, apex, 0);
            AirTransition(sm, fall, -1);

            // Touch down: Land when slow, straight to Run when moving.
            foreach (AnimatorState air in new[] { rise, apex, fall })
            {
                AnimatorStateTransition toRun = Instant(air.AddTransition(run));
                toRun.AddCondition(AnimatorConditionMode.If, 0, PlayerAnimationDriver.GROUNDED);
                toRun.AddCondition(AnimatorConditionMode.Greater, RUN_THRESHOLD, PlayerAnimationDriver.SPEED_X);
                Instant(air.AddTransition(land)).AddCondition(AnimatorConditionMode.If, 0, PlayerAnimationDriver.GROUNDED);
            }

            Instant(land.AddTransition(run)).AddCondition(AnimatorConditionMode.Greater, RUN_THRESHOLD, PlayerAnimationDriver.SPEED_X);
            AnimatorStateTransition landDone = Instant(land.AddTransition(idle));
            landDone.hasExitTime = true;
            landDone.exitTime = 1f;

            EditorUtility.SetDirty(controller);
        }

        private static AnimatorState AddState(AnimatorStateMachine sm, string name, AnimationClip clip, Vector3 pos)
        {
            AnimatorState state = sm.AddState(name, pos);
            state.motion = clip;
            state.writeDefaultValues = false;
            return state;
        }

        private static void AirTransition(AnimatorStateMachine sm, AnimatorState target, int phase)
        {
            AnimatorStateTransition t = Instant(sm.AddAnyStateTransition(target));
            t.canTransitionToSelf = false;
            t.AddCondition(AnimatorConditionMode.IfNot, 0, PlayerAnimationDriver.GROUNDED);
            t.AddCondition(AnimatorConditionMode.Equals, phase, PlayerAnimationDriver.AIR_PHASE);
        }

        /// <summary>Pixel art cuts between frames: no exit time, no blend.</summary>
        private static AnimatorStateTransition Instant(AnimatorStateTransition t)
        {
            t.hasExitTime = false;
            t.hasFixedDuration = true;
            t.duration = 0f;
            t.exitTime = 0f;
            return t;
        }

        private static int FrameIndex(string spriteName)
        {
            int us = spriteName.LastIndexOf('_');
            return us >= 0 && int.TryParse(spriteName.Substring(us + 1), out int i) ? i : 0;
        }

        private static string ToSnake(string pascal) =>
            string.Concat(pascal.Select((ch, i) => i > 0 && char.IsUpper(ch) ? "_" + char.ToLowerInvariant(ch) : char.ToLowerInvariant(ch).ToString()));

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }
}
