using Sightless.Core.Timing;
using Sightless.Player;
using UnityEditor;
using UnityEngine;
using SightlessInput = Sightless.Input;

namespace Sightless.EditorTools
{
    /// <summary>
    /// Upgrades the existing Player prefab from the DEV-02 stopgap to the real wiring:
    /// removes <see cref="MotorDebugInput"/>, adds <see cref="DspGameClock"/> +
    /// <see cref="SightlessInput.InputReader"/> (with SightlessControls.inputactions) +
    /// <see cref="SightlessInput.PlayerMotorInputBinder"/>, and puts an Animator with
    /// Disciple.controller on the Sprite child plus <see cref="PlayerAnimationDriver"/> on the root.
    /// Safe to run more than once. Run "Sightless/Build Disciple Animator" first.
    /// </summary>
    public static class PlayerPrefabBuilder
    {
        private const string PLAYER_PREFAB_PATH = "Assets/_Project/Prefabs/Player.prefab";
        private const string ACTIONS_PATH = "Assets/_Project/Input/SightlessControls.inputactions";
        private const string CONTROLLER_PATH = "Assets/_Project/Art/Characters/Disciple/Disciple.controller";

        /// <summary>Menu entry.</summary>
        [MenuItem("Sightless/Upgrade Player Prefab (Input + Animator)")]
        public static void Build()
        {
            var actions = AssetDatabase.LoadMainAssetAtPath(ACTIONS_PATH);
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(CONTROLLER_PATH);
            if (actions == null) throw new System.InvalidOperationException($"Missing {ACTIONS_PATH}.");
            if (controller == null) throw new System.InvalidOperationException($"Missing {CONTROLLER_PATH}; run Sightless/Build Disciple Animator first.");

            GameObject root = PrefabUtility.LoadPrefabContents(PLAYER_PREFAB_PATH);
            try
            {
                foreach (var old in root.GetComponents<MotorDebugInput>())
                    Object.DestroyImmediate(old, true);

                var clock = GetOrAdd<DspGameClock>(root);

                var reader = GetOrAdd<SightlessInput.InputReader>(root);
                var readerSo = new SerializedObject(reader);
                readerSo.FindProperty("actions").objectReferenceValue = actions;
                readerSo.FindProperty("clock").objectReferenceValue = clock;
                readerSo.ApplyModifiedPropertiesWithoutUndo();

                var binder = GetOrAdd<SightlessInput.PlayerMotorInputBinder>(root);
                var binderSo = new SerializedObject(binder);
                binderSo.FindProperty("reader").objectReferenceValue = reader;
                binderSo.ApplyModifiedPropertiesWithoutUndo();

                var spriteRenderer = root.GetComponentInChildren<SpriteRenderer>(true);
                if (spriteRenderer == null) throw new System.InvalidOperationException("Player prefab has no SpriteRenderer child.");
                var animator = GetOrAdd<Animator>(spriteRenderer.gameObject);
                animator.runtimeAnimatorController = controller;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                var driver = GetOrAdd<PlayerAnimationDriver>(root);
                var driverSo = new SerializedObject(driver);
                driverSo.FindProperty("motor").objectReferenceValue = root.GetComponent<PlayerMotor>();
                driverSo.FindProperty("animator").objectReferenceValue = animator;
                driverSo.FindProperty("spriteRenderer").objectReferenceValue = spriteRenderer;
                driverSo.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, PLAYER_PREFAB_PATH);
                Debug.Log($"[PlayerPrefabBuilder] upgraded {PLAYER_PREFAB_PATH}");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Batchmode entry: <c>-executeMethod Sightless.EditorTools.PlayerPrefabBuilder.BuildFromCommandLine</c>.</summary>
        public static void BuildFromCommandLine()
        {
            Build();
            AssetDatabase.SaveAssets();
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            return go.TryGetComponent(out T existing) ? existing : go.AddComponent<T>();
        }
    }
}
