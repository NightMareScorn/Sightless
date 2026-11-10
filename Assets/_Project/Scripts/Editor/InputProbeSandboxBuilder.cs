using System;
using Sightless.Core.Timing;
using Sightless.Input;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Sightless.EditorTools
{
    /// <summary>
    /// Builds the DEV-04 scene Sandbox/InputProbe: a camera with an AudioListener and one
    /// GameObject holding <see cref="DspGameClock"/>, <see cref="InputReader"/> (wired to
    /// SightlessControls.inputactions) and <see cref="InputLatencyProbe"/>. The scene is
    /// rebuilt every time. Menu: Sightless → Build Input Probe Sandbox.
    /// </summary>
    public static class InputProbeSandboxBuilder
    {
        private const string SCENE_PATH = "Assets/_Project/Scenes/Sandbox/InputProbe.unity";
        private const string ACTIONS_PATH = "Assets/_Project/Input/SightlessControls.inputactions";
        private static readonly Color VOID = new Color32(0x0b, 0x0a, 0x12, 0xff);

        /// <summary>Rebuilds the probe scene.</summary>
        [MenuItem("Sightless/Build Input Probe Sandbox")]
        public static void Build()
        {
            // Loaded as a plain Object so the editor assembly needs no Unity.InputSystem reference.
            UnityEngine.Object actions = AssetDatabase.LoadMainAssetAtPath(ACTIONS_PATH);
            if (actions == null) throw new InvalidOperationException($"Missing {ACTIONS_PATH}");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5.625f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = VOID;
            camGo.AddComponent<AudioListener>();

            var probeGo = new GameObject("Input Probe");
            var clock = probeGo.AddComponent<DspGameClock>();
            var reader = probeGo.AddComponent<InputReader>();
            var probe = probeGo.AddComponent<InputLatencyProbe>();
            SetReference(reader, "actions", actions);
            SetReference(reader, "clock", clock);
            SetReference(probe, "reader", reader);
            SetReference(probe, "clock", clock);

            EditorSceneManager.SaveScene(scene, SCENE_PATH);
            AssetDatabase.SaveAssets();
            Debug.Log($"[InputProbeSandboxBuilder] built {SCENE_PATH}");
        }

        /// <summary>Batchmode entry: <c>-executeMethod Sightless.EditorTools.InputProbeSandboxBuilder.BuildFromCommandLine</c>.</summary>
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

        private static void SetReference(UnityEngine.Object target, string field, UnityEngine.Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty property = so.FindProperty(field);
            if (property == null) throw new InvalidOperationException($"{target.GetType().Name} has no field '{field}'");
            property.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
