using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Sightless.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Sightless.Tests.Scenes
{
    /// <summary>
    /// Opens every scene in Scenes/Sandbox and fails when a Sightless component has an empty
    /// serialized <see cref="Object"/> reference. Added after InputProbe and CombatSandbox were both
    /// committed with unassigned references. Fields marked <see cref="OptionalReferenceAttribute"/>
    /// are skipped. The scenes of the game are scanned too.
    /// </summary>
    public class SandboxSceneReferenceTests
    {
        private const string SANDBOX_DIR = "Assets/_Project/Scenes/Sandbox";
        private const string PROLOGUE = "Assets/_Project/Scenes/Prologue.unity";
        private const string AREA1 = "Assets/_Project/Scenes/Area1.unity";
        private const string MAIN_MENU = "Assets/_Project/Scenes/MainMenu.unity";
        private const string ENDING = "Assets/_Project/Scenes/Ending.unity";

        private static IEnumerable<string> SandboxScenes() =>
            AssetDatabase.FindAssets("t:Scene", new[] { SANDBOX_DIR })
                .Select(AssetDatabase.GUIDToAssetPath)
                .OrderBy(p => p, StringComparer.Ordinal);

        private static IEnumerable<string> ScannedScenes() => SandboxScenes().Append(PROLOGUE).Append(AREA1).Append(MAIN_MENU).Append(ENDING);

        [TearDown]
        public void TearDown()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [Test]
        public void SandboxFolder_HasScenes()
        {
            Assert.IsNotEmpty(SandboxScenes().ToList());
        }

        [TestCaseSource(nameof(ScannedScenes))]
        public void Scene_HasNoMissingSightlessReferences(string scenePath)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var missing = new List<string>();

            foreach (GameObject root in scene.GetRootGameObjects())
            foreach (MonoBehaviour mb in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null)
                {
                    missing.Add($"{root.name}: missing script");
                    continue;
                }
                Type type = mb.GetType();
                if (type.Namespace == null || !type.Namespace.StartsWith("Sightless", StringComparison.Ordinal)) continue;

                foreach (FieldInfo f in SerializedReferenceFields(type))
                {
                    if (f.GetValue(mb) is Object o && o != null) continue;
                    missing.Add($"{PathOf(mb.transform)} / {type.Name}.{f.Name}");
                }
            }

            Assert.IsEmpty(missing, $"{scenePath} has unassigned references:\n  " + string.Join("\n  ", missing));
        }

        private static IEnumerable<FieldInfo> SerializedReferenceFields(Type type)
        {
            const BindingFlags FLAGS = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            for (Type t = type; t != null && t != typeof(MonoBehaviour); t = t.BaseType)
            {
                foreach (FieldInfo f in t.GetFields(FLAGS))
                {
                    if (!typeof(Object).IsAssignableFrom(f.FieldType)) continue;
                    if (f.IsDefined(typeof(NonSerializedAttribute))) continue;
                    if (!f.IsPublic && !f.IsDefined(typeof(SerializeField))) continue;
                    if (f.IsDefined(typeof(OptionalReferenceAttribute))) continue;
                    yield return f;
                }
            }
        }

        private static string PathOf(Transform t) =>
            t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
    }
}
