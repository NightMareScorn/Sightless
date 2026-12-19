using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Sightless.EditorTools
{
    /// <summary>
    /// ART-05: builds the sprite AnimationClips and controllers of the Elder, the Master and the three enemies from their
    /// sheets (one clip per sheet, like <see cref="PlayerAnimatorBuilder"/> for the Disciple). Existing assets are updated in
    /// place (GUIDs kept). Each controller has an int parameter <c>State</c> (the state's index: ElderAnim / EnemyAnim) and an
    /// instant Any State transition into each state (no exit time, no blend). In the scenes the drivers
    /// (ElderAnimationDriver, EnemyAnimationDriver) run the Animator at speed 0 and set state and frame from the game clock.
    /// Clips animate SpriteRenderer.m_Sprite on the Animator's own GameObject.
    /// Menu: Sightless → Build NPC Animators. Batchmode: <see cref="BuildFromCommandLine"/>.
    /// </summary>
    public static class NpcAnimatorBuilder
    {
        /// <summary>One clip: state name (= enum name), sheet action, frame rate, loop.</summary>
        internal readonly struct ClipSpec
        {
            public readonly string State;
            public readonly string Action;
            public readonly float Fps;
            public readonly bool Loop;

            public ClipSpec(string state, string action, float fps, bool loop)
            {
                State = state;
                Action = action;
                Fps = fps;
                Loop = loop;
            }
        }

        /// <summary>One character: art folder, sheet prefix (<c>chr_elder</c>), controller name and clips in State order.</summary>
        internal sealed class CharacterSpec
        {
            public readonly string Name;
            public readonly string Dir;
            public readonly string Prefix;
            public readonly ClipSpec[] Clips;

            public CharacterSpec(string name, string dir, string prefix, ClipSpec[] clips)
            {
                Name = name;
                Dir = dir;
                Prefix = prefix;
                Clips = clips;
            }

            public string ControllerPath => $"{Dir}/{Name}.controller";
            public string ClipDir => $"{Dir}/Animations";
            public string ClipPath(ClipSpec c) => $"{ClipDir}/anim_{Prefix.Substring(Prefix.IndexOf('_') + 1)}_{c.Action}.anim";
            public string SheetPath(ClipSpec c) => $"{Dir}/{Prefix}_{c.Action}.png";
        }

        private const string CHARACTERS = "Assets/_Project/Art/Characters";
        private const string ENEMIES = "Assets/_Project/Art/Enemies";

        // fps: user brief 2026-12-12 (idle / talk ~6, walk ~10); one-shots at the art bible §8 rates. Tell is stretched by
        // the driver over the wind-up, so its rate only sets the clip's length.
        private static ClipSpec[] EnemyClips() => new[]
        {
            new ClipSpec("Idle", "idle", 6f, true),
            new ClipSpec("Walk", "walk", 10f, true),
            new ClipSpec("Tell", "tell", 8f, false),
            new ClipSpec("Attack", "attack", 12f, false),
            new ClipSpec("Recovery", "recovery", 8f, false),
            new ClipSpec("Hurt", "hurt", 10f, false),
            new ClipSpec("Stagger", "stagger", 8f, false),
            new ClipSpec("Death", "death", 10f, false),
        };

        /// <summary>Elder: states in ElderAnim order.</summary>
        internal static readonly CharacterSpec ELDER = new CharacterSpec("Elder", $"{CHARACTERS}/Elder", "chr_elder", new[]
        {
            new ClipSpec("Idle", "idle", 6f, true),
            new ClipSpec("Talk", "talk", 6f, true),
            new ClipSpec("Walk", "walk", 10f, true),
            new ClipSpec("Pushed", "pushed", 8f, false),
            new ClipSpec("Fall", "fall", 8f, false),
            new ClipSpec("Palm", "palm", 10f, false),
        });

        /// <summary>Master: Idle and Talk (ElderAnim 0 and 1). No actor uses it yet.</summary>
        internal static readonly CharacterSpec MASTER = new CharacterSpec("Master", $"{CHARACTERS}/Master", "chr_master", new[]
        {
            new ClipSpec("Idle", "idle", 6f, true),
            new ClipSpec("Talk", "talk", 6f, true),
        });

        /// <summary>Saber Bandit: states in EnemyAnim order.</summary>
        internal static readonly CharacterSpec SABER = new CharacterSpec("Saber", $"{ENEMIES}/Saber", "enm_saber", EnemyClips());
        /// <summary>Spearman.</summary>
        internal static readonly CharacterSpec SPEAR = new CharacterSpec("Spear", $"{ENEMIES}/Spear", "enm_spear", EnemyClips());
        /// <summary>Dart Thrower.</summary>
        internal static readonly CharacterSpec DART = new CharacterSpec("Dart", $"{ENEMIES}/Dart", "enm_dart", EnemyClips());

        /// <summary>The Gatekeeper boss (ART-09): states in GatekeeperAnim order.</summary>
        internal static readonly CharacterSpec GATEKEEPER = new CharacterSpec("Gatekeeper", "Assets/_Project/Art/Bosses/Gatekeeper",
            "boss_gatekeeper", new[]
            {
                new ClipSpec("Idle", "idle", 6f, true),
                new ClipSpec("Walk", "walk", 8f, true),
                new ClipSpec("Backstep", "backstep", 8f, false),
                new ClipSpec("Block", "block", 8f, false),
                new ClipSpec("Tell", "tell", 6f, false),
                new ClipSpec("Slash", "slash", 12f, false),
                new ClipSpec("Thrust", "thrust", 12f, false),
                new ClipSpec("Heavy", "heavy", 8f, false),
                new ClipSpec("Darts", "darts", 10f, false),
                new ClipSpec("Stagger", "stagger", 8f, false),
                new ClipSpec("Death", "death", 8f, false),
            });

        /// <summary>Every character this builds.</summary>
        internal static readonly CharacterSpec[] ALL = { ELDER, MASTER, SABER, SPEAR, DART, GATEKEEPER };

        /// <summary>Creates or updates every clip and controller.</summary>
        [MenuItem("Sightless/Build NPC Animators")]
        public static void Build()
        {
            foreach (CharacterSpec c in ALL) Build(c);
            AssetDatabase.SaveAssets();
            Debug.Log($"[NpcAnimatorBuilder] built {ALL.Length} controllers");
        }

        /// <summary>Batchmode entry: <c>-executeMethod Sightless.EditorTools.NpcAnimatorBuilder.BuildFromCommandLine</c>.</summary>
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

        /// <summary>Builds one character's clips and controller; returns the controller.</summary>
        internal static AnimatorController Build(CharacterSpec spec)
        {
            EnsureFolder(spec.ClipDir);
            var clips = spec.Clips.Select(c => BuildClip(spec, c)).ToArray();
            return BuildController(spec, clips);
        }

        /// <summary>The character's clips in State order (built first if missing).</summary>
        internal static AnimationClip[] Clips(CharacterSpec spec)
        {
            AnimationClip[] clips = spec.Clips.Select(c => AssetDatabase.LoadAssetAtPath<AnimationClip>(spec.ClipPath(c))).ToArray();
            if (clips.Any(c => c == null)) Build(spec);
            return spec.Clips.Select(c => AssetDatabase.LoadAssetAtPath<AnimationClip>(spec.ClipPath(c))).ToArray();
        }

        /// <summary>The character's controller (built first if missing).</summary>
        internal static AnimatorController Controller(CharacterSpec spec) =>
            AssetDatabase.LoadAssetAtPath<AnimatorController>(spec.ControllerPath) ?? Build(spec);

        /// <summary>The first sprite of a sheet (the body's resting sprite in the scene).</summary>
        internal static Sprite FirstSprite(CharacterSpec spec) => Sprites(spec.SheetPath(spec.Clips[0]))[0];

        private static Sprite[] Sprites(string sheetPath)
        {
            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(sheetPath).OfType<Sprite>()
                .OrderBy(s => FrameIndex(s.name)).ToArray();
            if (sprites.Length == 0) throw new InvalidOperationException($"No sprites in {sheetPath}.");
            return sprites;
        }

        private static AnimationClip BuildClip(CharacterSpec spec, ClipSpec c)
        {
            Sprite[] sprites = Sprites(spec.SheetPath(c));
            string clipPath = spec.ClipPath(c);
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            bool isNew = clip == null;
            if (isNew) clip = new AnimationClip();
            clip.ClearCurves();
            clip.frameRate = c.Fps;

            // One key per frame, no closing key: Unity already gives a sprite clip one frame after its last key, so the clip
            // is n / fps long and frame k starts at normalized k / n (the drivers time the hit frame on that).
            var keys = new ObjectReferenceKeyframe[sprites.Length];
            for (int i = 0; i < sprites.Length; i++)
                keys[i] = new ObjectReferenceKeyframe { time = i / c.Fps, value = sprites[i] };
            AnimationUtility.SetObjectReferenceCurve(clip,
                EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite"), keys);

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = c.Loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            if (isNew) AssetDatabase.CreateAsset(clip, clipPath);
            else EditorUtility.SetDirty(clip);
            return clip;
        }

        private static AnimatorController BuildController(CharacterSpec spec, IReadOnlyList<AnimationClip> clips)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(spec.ControllerPath)
                             ?? AnimatorController.CreateAnimatorControllerAtPath(spec.ControllerPath);
            foreach (AnimatorControllerParameter p in controller.parameters) controller.RemoveParameter(p);
            controller.AddParameter("State", AnimatorControllerParameterType.Int);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            foreach (ChildAnimatorState s in sm.states) sm.RemoveState(s.state);
            foreach (AnimatorStateTransition t in sm.anyStateTransitions) sm.RemoveAnyStateTransition(t);

            for (int i = 0; i < spec.Clips.Length; i++)
            {
                AnimatorState state = sm.AddState(spec.Clips[i].State, new Vector3(300 + 260 * (i % 2), 80 * i));
                state.motion = clips[i];
                state.writeDefaultValues = false;
                if (i == 0) sm.defaultState = state;
                AnimatorStateTransition t = sm.AddAnyStateTransition(state);
                t.hasExitTime = false;
                t.hasFixedDuration = true;
                t.duration = 0f;
                t.exitTime = 0f;
                t.canTransitionToSelf = false;
                t.AddCondition(AnimatorConditionMode.Equals, i, "State");
            }
            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static int FrameIndex(string spriteName)
        {
            int us = spriteName.LastIndexOf('_');
            return us >= 0 && int.TryParse(spriteName.Substring(us + 1), out int i) ? i : 0;
        }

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
