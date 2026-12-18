using System;
using System.Collections.Generic;
using System.Reflection;
using Sightless.Audio;
using Sightless.Dialogue;
using Sightless.Settings;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace Sightless.EditorTools
{
    /// <summary>
    /// Makes the game's mixer (DEV-11): <c>Audio/SightlessMixer.mixer</c> with Master and the groups Music, Ambience, TextSounds
    /// and Combat under it, each with its volume exposed as <c>MusicVol</c> and so on, the config asset the game finds it
    /// by, and the group of every AudioSource, <see cref="AudioCueScheduler"/> and <see cref="TextBlipPlayer"/> already in a
    /// scene or prefab (loops named <c>amb_*</c> to Ambience, every other source to Combat). Safe to run again: it keeps what
    /// exists and only fills what is empty. Batchmode: <c>-executeMethod Sightless.EditorTools.MixerSetup.Run</c>.
    /// </summary>
    public static class MixerSetup
    {
        private const string MIXER_PATH = "Assets/_Project/Audio/SightlessMixer.mixer";
        private const string CONFIG_PATH = "Assets/_Project/Resources/SightlessMixerConfig.asset";

        /// <summary>Menu entry.</summary>
        [MenuItem("Sightless/Audio/Set Up Mixer")]
        public static void Run()
        {
            AudioMixer mixer = EnsureMixer();
            SightlessMixerConfig config = EnsureConfig(mixer);
            int n = RouteAssets(config);
            AssetDatabase.SaveAssets();
            Debug.Log($"[MixerSetup] mixer and config ready; {n} object(s) routed.");
        }

        // The mixer authoring types are internal to the Editor, so they are driven by reflection.
        private const BindingFlags ANY = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        private static Type EditorType(string name) =>
            typeof(Editor).Assembly.GetType("UnityEditor.Audio." + name, throwOnError: true);

        private static object Call(object target, string method, params object[] args)
        {
            Type t = target as Type ?? target.GetType();
            MethodInfo m = t.GetMethod(method, ANY);
            if (m == null) throw new MissingMethodException(t.FullName, method);
            return m.Invoke(target is Type ? null : target, args);
        }

        private static AudioMixer EnsureMixer()
        {
            var existing = AssetDatabase.LoadAssetAtPath<AudioMixer>(MIXER_PATH);
            if (existing != null) return existing;

            Type controllerType = EditorType("AudioMixerController");
            object controller = Call(controllerType, "CreateMixerControllerAtPath", MIXER_PATH);
            object master = controllerType.GetProperty("masterGroup", ANY).GetValue(controller);
            var exposed = new List<(object guid, string name)> { (Call(master, "GetGUIDForVolume"), MixerParameters.Of(VolumeGroup.Master)) };
            foreach (VolumeGroup g in new[] { VolumeGroup.Music, VolumeGroup.Ambience, VolumeGroup.TextSounds, VolumeGroup.Combat })
            {
                object group = Call(controller, "CreateNewGroup", g.ToString(), true);
                Call(controller, "AddChildToParent", group, master);
                exposed.Add((Call(group, "GetGUIDForVolume"), MixerParameters.Of(g)));
            }

            PropertyInfo prop = controllerType.GetProperty("exposedParameters", ANY);
            Type itemType = prop.PropertyType.GetElementType();
            Array array = Array.CreateInstance(itemType, exposed.Count);
            for (int i = 0; i < exposed.Count; i++)
            {
                object item = Activator.CreateInstance(itemType);
                itemType.GetField("guid", ANY).SetValue(item, exposed[i].guid);
                itemType.GetField("name", ANY).SetValue(item, exposed[i].name);
                array.SetValue(item, i);
            }
            prop.SetValue(controller, array);
            EditorUtility.SetDirty((UnityEngine.Object)controller);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(MIXER_PATH);
            return AssetDatabase.LoadAssetAtPath<AudioMixer>(MIXER_PATH);
        }

        private static SightlessMixerConfig EnsureConfig(AudioMixer mixer)
        {
            var config = AssetDatabase.LoadAssetAtPath<SightlessMixerConfig>(CONFIG_PATH);
            if (config == null)
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(CONFIG_PATH));
                config = ScriptableObject.CreateInstance<SightlessMixerConfig>();
                AssetDatabase.CreateAsset(config, CONFIG_PATH);
            }
            config.Set(mixer, Find(mixer, "Master"), Find(mixer, "Master/Music"), Find(mixer, "Master/Ambience"),
                Find(mixer, "Master/TextSounds"), Find(mixer, "Master/Combat"));
            EditorUtility.SetDirty(config);
            return config;
        }

        private static AudioMixerGroup Find(AudioMixer mixer, string path)
        {
            AudioMixerGroup[] found = mixer.FindMatchingGroups(path);
            return found.Length > 0 ? found[0] : null;
        }

        private static int RouteAssets(SightlessMixerConfig config)
        {
            int changed = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/_Project/Scenes" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int n = RouteRoots(scene.GetRootGameObjects(), config);
                if (n > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }
                changed += n;
            }
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project/Prefabs" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                int n = RouteRoots(new[] { root }, config);
                if (n > 0) PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
                changed += n;
            }
            return changed;
        }

        private static int RouteRoots(GameObject[] roots, SightlessMixerConfig config)
        {
            int changed = 0;
            foreach (GameObject root in roots)
            {
                foreach (AudioSource s in root.GetComponentsInChildren<AudioSource>(true))
                {
                    if (s.outputAudioMixerGroup != null) continue;
                    bool ambience = s.clip != null && s.clip.name.StartsWith("amb_");
                    s.outputAudioMixerGroup = config.Group(ambience ? VolumeGroup.Ambience : VolumeGroup.Combat);
                    EditorUtility.SetDirty(s);
                    changed++;
                }
                foreach (AudioCueScheduler s in root.GetComponentsInChildren<AudioCueScheduler>(true))
                    changed += Assign(s, "output", config.Group(VolumeGroup.Combat));
                foreach (TextBlipPlayer s in root.GetComponentsInChildren<TextBlipPlayer>(true))
                    changed += Assign(s, "output", config.Group(VolumeGroup.TextSounds));
            }
            return changed;
        }

        private static int Assign(UnityEngine.Object target, string property, AudioMixerGroup group)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(property);
            if (p == null || p.objectReferenceValue != null) return 0;
            p.objectReferenceValue = group;
            so.ApplyModifiedPropertiesWithoutUndo();
            return 1;
        }
    }
}
