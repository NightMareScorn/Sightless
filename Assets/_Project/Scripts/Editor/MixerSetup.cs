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
    /// Makes the game's mixer (DEV-11, AUD-04): <c>Audio/SightlessMixer.mixer</c> with Master and the groups Music, Ambience,
    /// TextSounds and Combat under it, each with its volume exposed as <c>MusicVol</c> and so on; Combat has two children,
    /// <c>Tells</c> (attack tells and the hit sound, never filtered) and <c>Effects</c> (every other combat sound); Music,
    /// Ambience, TextSounds and Effects each have a low-pass (Lowpass Simple at 22 kHz) with its cutoff exposed as
    /// <c>MusicLowpass</c>, <c>AmbienceLowpass</c>, <c>TextSoundsLowpass</c> and <c>EffectsLowpass</c>, which the hit muffle drives
    /// (GDD 3.5). Also the config asset the game finds it by, and the group of every AudioSource and
    /// <see cref="TextBlipPlayer"/> already in a scene or prefab (loops named <c>amb_*</c> to Ambience, every other source to
    /// Effects; a source on plain Combat is moved to Effects). Safe to run again: it keeps what exists and only fills what is
    /// missing. Batchmode: <c>-executeMethod Sightless.EditorTools.MixerSetup.Run</c>.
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
            EnsureStructure(mixer);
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

        /// <summary>A field or a property of an Editor-internal object.</summary>
        private static object Member(object target, string name)
        {
            Type t = target.GetType();
            FieldInfo f = t.GetField(name, ANY);
            if (f != null) return f.GetValue(target);
            PropertyInfo p = t.GetProperty(name, ANY);
            if (p == null) throw new MissingMemberException(t.FullName, name);
            return p.GetValue(target);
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

        private const string LOWPASS_EFFECT = "Lowpass Simple";
        private const string CUTOFF = "Cutoff freq";

        /// <summary>Combat's children Tells and Effects, and the exposed low-pass of the groups a hit muffles (AUD-04).</summary>
        private static void EnsureStructure(AudioMixer mixer)
        {
            Type controllerType = EditorType("AudioMixerController");
            Type effectType = EditorType("AudioMixerEffectController");
            object controller = mixer;
            var groups = new Dictionary<string, object>();
            foreach (object g in (System.Collections.IEnumerable)Call(controller, "GetAllAudioGroupsSlow"))
                groups[((UnityEngine.Object)g).name] = g;

            foreach (string child in new[] { "Tells", "Effects" })
            {
                if (groups.ContainsKey(child)) continue;
                object group = Call(controller, "CreateNewGroup", child, true);
                Call(controller, "AddChildToParent", group, groups["Combat"]);
                groups[child] = group;
            }

            PropertyInfo prop = controllerType.GetProperty("exposedParameters", ANY);
            Type itemType = prop.PropertyType.GetElementType();
            var exposed = new List<object>();
            foreach (object item in (Array)prop.GetValue(controller)) exposed.Add(item);
            bool changed = false;

            foreach ((string groupName, string parameter) in new[]
                     { ("Music", "MusicLowpass"), ("Ambience", "AmbienceLowpass"), ("TextSounds", "TextSoundsLowpass"), ("Effects", "EffectsLowpass") })
            {
                object group = groups[groupName];
                object effect = null;
                foreach (object e in (Array)Member(group, "effects"))
                    if ((string)Member(e, "effectName") == LOWPASS_EFFECT) effect = e;
                if (effect == null)
                {
                    effect = Activator.CreateInstance(effectType, LOWPASS_EFFECT);
                    Call(effect, "PreallocateGUIDs");
                    Call(controller, "AddNewSubAsset", effect, false);
                    int count = ((Array)Member(group, "effects")).Length;
                    Call(group, "InsertEffect", effect, count);
                    changed = true;
                }
                object guid = Call(effect, "GetGUIDForParameter", CUTOFF);
                bool has = false;
                foreach (object item in exposed)
                    if ((string)itemType.GetField("name", ANY).GetValue(item) == parameter) has = true;
                if (!has)
                {
                    object item = Activator.CreateInstance(itemType);
                    itemType.GetField("guid", ANY).SetValue(item, guid);
                    itemType.GetField("name", ANY).SetValue(item, parameter);
                    exposed.Add(item);
                    changed = true;
                }
                // The cutoff starts wide open in every snapshot (a new Lowpass Simple defaults to 5 kHz).
                foreach (object snapshot in (Array)Member(controller, "snapshots"))
                    Call(effect, "SetValueForParameter", controller, snapshot, CUTOFF, 22000f);
            }

            Array array = Array.CreateInstance(itemType, exposed.Count);
            for (int i = 0; i < exposed.Count; i++) array.SetValue(exposed[i], i);
            prop.SetValue(controller, array);
            EditorUtility.SetDirty((UnityEngine.Object)controller);
            AssetDatabase.SaveAssets();
            if (changed) AssetDatabase.ImportAsset(MIXER_PATH);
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
            config.SetCombatChildren(Find(mixer, "Master/Combat/Tells"), Find(mixer, "Master/Combat/Effects"));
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
                    // Not on plain Combat any more: its volume bar stays, but a sound must sit in Tells or Effects (AUD-04).
                    if (s.outputAudioMixerGroup != null && s.outputAudioMixerGroup != config.Group(VolumeGroup.Combat)) continue;
                    bool ambience = s.clip != null && s.clip.name.StartsWith("amb_");
                    s.outputAudioMixerGroup = ambience ? config.Group(VolumeGroup.Ambience) : config.Effects;
                    EditorUtility.SetDirty(s);
                    changed++;
                }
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
