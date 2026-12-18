using Sightless.Calibration;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sightless.EditorTools
{
    /// <summary>
    /// Sets up the calibration assets (DEV-11): the five placeholder sounds are imported as uncompressed PCM that is preloaded (a tick
    /// must start on time), the <see cref="MenuSoundsConfig"/> in Resources points at them, and the Bootstrap scene has its
    /// <see cref="BootstrapLoader"/>. Safe to run again. Batchmode: <c>-executeMethod Sightless.EditorTools.CalibrationSetup.Run</c>.
    /// </summary>
    public static class CalibrationSetup
    {
        private const string SFX = "Assets/_Project/Audio/SFX/_placeholder/";
        private const string CONFIG_PATH = "Assets/_Project/Resources/SightlessMenuSounds.asset";
        private const string BOOTSTRAP = "Assets/_Project/Scenes/Bootstrap.unity";

        /// <summary>Menu entry.</summary>
        [MenuItem("Sightless/Audio/Set Up Calibration")]
        public static void Run()
        {
            var move = Sound("sfx_ui_move_ph");
            var confirm = Sound("sfx_ui_confirm_ph");
            var bell = Sound("sfx_calib_bell_ph");
            var tick = Sound("sfx_calib_tick_ph");
            var countIn = Sound("sfx_calib_countin_ph");

            var config = AssetDatabase.LoadAssetAtPath<MenuSoundsConfig>(CONFIG_PATH);
            if (config == null)
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(CONFIG_PATH));
                config = ScriptableObject.CreateInstance<MenuSoundsConfig>();
                AssetDatabase.CreateAsset(config, CONFIG_PATH);
            }
            config.Set(move, confirm, bell, tick, countIn);
            EditorUtility.SetDirty(config);

            Scene scene = EditorSceneManager.OpenScene(BOOTSTRAP, OpenSceneMode.Single);
            GameObject systems = GameObject.Find("[Systems]");
            if (systems != null && systems.GetComponent<BootstrapLoader>() == null)
            {
                systems.AddComponent<BootstrapLoader>();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[CalibrationSetup] sounds, config and Bootstrap loader ready.");
        }

        private static AudioClip Sound(string name)
        {
            string path = SFX + name + ".wav";
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new System.InvalidOperationException("Missing " + path);
            AudioImporterSampleSettings s = importer.defaultSampleSettings;
            s.loadType = AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = AudioCompressionFormat.PCM;
            s.preloadAudioData = true;
            importer.defaultSampleSettings = s;
            importer.forceToMono = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
    }
}
