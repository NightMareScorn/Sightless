using System;
using System.Linq;
using Sightless.Combat;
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

        private const string STRIKE_CONFIG = "Assets/_Project/Data/Config/StrikeConfig.asset";
        private const string MOVEMENT_CONFIG = "Assets/_Project/Data/Config/PlayerMovementConfig.asset";
        private const string HEALTH_CONFIG = "Assets/_Project/Data/Config/PlayerHealthConfig.asset";

        /// <summary>The combat actions, in controller order (ART-14).</summary>
        private static readonly DiscipleAction[] ACTIONS =
        {
            DiscipleAction.Strike1, DiscipleAction.Strike2, DiscipleAction.Strike3, DiscipleAction.Counter,
            DiscipleAction.Roll, DiscipleAction.ParryStance, DiscipleAction.ParrySuccess, DiscipleAction.Hurt,
            DiscipleAction.Heal, DiscipleAction.Death,
        };

        /// <summary>Creates or updates the locomotion and combat clips and the controller.</summary>
        [MenuItem("Sightless/Build Disciple Animator")]
        public static void Build()
        {
            EnsureFolder(CLIP_DIR);
            var clips = CLIPS.ToDictionary(c => c.State, c => BuildClip(c));
            foreach (DiscipleAction a in ACTIONS) clips[DiscipleActionSelector.StateName(a)] = BuildActionClip(a);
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

        /// <summary>Frame times (s) of a combat clip, from the Strike, roll and Tea configs (defaults when one is missing).</summary>
        private static double[] ActionFrameSeconds(DiscipleAction action)
        {
            var strikeConfig = AssetDatabase.LoadAssetAtPath<StrikeConfig>(STRIKE_CONFIG);
            var movement = AssetDatabase.LoadAssetAtPath<PlayerMovementConfig>(MOVEMENT_CONFIG);
            var health = AssetDatabase.LoadAssetAtPath<PlayerHealthConfig>(HEALTH_CONFIG);
            StrikeFrameData strike = strikeConfig != null ? strikeConfig.ToFrameData() : StrikeFrameData.GddDefault;
            double roll = movement != null ? movement.RollDuration : 0.3;
            double heal = health != null ? health.Tea.LockSeconds : 0.4;
            return DiscipleClipTimings.FrameSeconds(action, strike, roll, heal);
        }

        /// <summary>
        /// One key per frame at its start time. The last frame holds (the clip does not loop); a closing key one tick before the
        /// end makes the clip as long as the sum of its frames, not one frame short.
        /// </summary>
        private static AnimationClip BuildActionClip(DiscipleAction action)
        {
            string state = DiscipleActionSelector.StateName(action);
            string sheetPath = $"{ART_DIR}/chr_disciple_{ToSnake(state)}.png";
            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(sheetPath).OfType<Sprite>()
                .OrderBy(s => FrameIndex(s.name)).ToArray();
            double[] seconds = ActionFrameSeconds(action);
            if (sprites.Length != seconds.Length)
                throw new InvalidOperationException($"{sheetPath}: {sprites.Length} sprites, expected {seconds.Length}.");

            const float fps = 60f;
            string clipPath = $"{CLIP_DIR}/anim_disciple_{ToSnake(state)}.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            bool isNew = clip == null;
            if (isNew) clip = new AnimationClip();
            clip.ClearCurves();
            clip.frameRate = fps;

            var keys = new System.Collections.Generic.List<ObjectReferenceKeyframe>();
            for (int i = 0; i < sprites.Length; i++)
                keys.Add(new ObjectReferenceKeyframe { time = (float)DiscipleClipTimings.FrameStart(seconds, i), value = sprites[i] });
            float closing = (float)(DiscipleClipTimings.Total(seconds) - 1.0 / fps);
            if (closing > keys[keys.Count - 1].time + 1e-5f)
                keys.Add(new ObjectReferenceKeyframe { time = closing, value = sprites[sprites.Length - 1] });

            var binding = EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite");
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keys.ToArray());
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = false;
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
            controller.AddParameter(PlayerAnimationDriver.ACTION, AnimatorControllerParameterType.Int);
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

            // Airborne: Any State picks the phase (also covers walking off a ledge and the double jump). Only while no combat
            // action plays (ART-14: an air Strike or a hurt in the air keeps its clip).
            AirTransition(sm, rise, 1);
            AirTransition(sm, apex, 0);
            AirTransition(sm, fall, -1);

            // Combat actions (ART-14): the driver sets Action; each state ends when it is 0 again.
            for (int i = 0; i < ACTIONS.Length; i++)
            {
                DiscipleAction a = ACTIONS[i];
                AnimatorState state = AddState(sm, DiscipleActionSelector.StateName(a), clips[DiscipleActionSelector.StateName(a)],
                    new Vector3(1000, -120 + i * 60));
                AnimatorStateTransition any = Instant(sm.AddAnyStateTransition(state));
                any.canTransitionToSelf = false;
                any.AddCondition(AnimatorConditionMode.Equals, (int)a, PlayerAnimationDriver.ACTION);
                BackToLocomotion(state, idle, run, rise, apex, fall);
            }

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

        /// <summary>Action over: straight to the air pose in the air, Run when moving, else Idle (no idle flash between).</summary>
        private static void BackToLocomotion(AnimatorState from, AnimatorState idle, AnimatorState run, AnimatorState rise,
            AnimatorState apex, AnimatorState fall)
        {
            var air = new[] { (rise, 1), (apex, 0), (fall, -1) };
            foreach ((AnimatorState to, int phase) in air)
            {
                AnimatorStateTransition t = Instant(from.AddTransition(to));
                t.AddCondition(AnimatorConditionMode.Equals, 0, PlayerAnimationDriver.ACTION);
                t.AddCondition(AnimatorConditionMode.IfNot, 0, PlayerAnimationDriver.GROUNDED);
                t.AddCondition(AnimatorConditionMode.Equals, phase, PlayerAnimationDriver.AIR_PHASE);
            }

            AnimatorStateTransition toRun = Instant(from.AddTransition(run));
            toRun.AddCondition(AnimatorConditionMode.Equals, 0, PlayerAnimationDriver.ACTION);
            toRun.AddCondition(AnimatorConditionMode.If, 0, PlayerAnimationDriver.GROUNDED);
            toRun.AddCondition(AnimatorConditionMode.Greater, RUN_THRESHOLD, PlayerAnimationDriver.SPEED_X);

            AnimatorStateTransition toIdle = Instant(from.AddTransition(idle));
            toIdle.AddCondition(AnimatorConditionMode.Equals, 0, PlayerAnimationDriver.ACTION);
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
            t.AddCondition(AnimatorConditionMode.Equals, 0, PlayerAnimationDriver.ACTION);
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
