using UnityEngine;

namespace Sightless.Settings
{
    /// <summary>
    /// Pushes the five volume bars to the mixer's exposed parameters (<see cref="VolumeMath.PercentToDb"/>): at start and
    /// every time a setting changes. Created by itself before the first scene loads and kept between scenes, so it works
    /// when a scene is played directly in the Editor too.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MixerVolumeApplier : MonoBehaviour
    {
        private SightlessMixerConfig _config;
        private GameSettings _settings;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (AudioRoutes.Config == null) return;
            var go = new GameObject("[Mixer volumes]") { hideFlags = HideFlags.DontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<MixerVolumeApplier>();
        }

        /// <summary>Applies the volumes of <paramref name="settings"/> to the mixer of <paramref name="config"/>.</summary>
        public static void Apply(SightlessMixerConfig config, GameSettings settings)
        {
            if (config == null || config.Mixer == null || settings == null) return;
            Apply(settings, (name, db) => config.Mixer.SetFloat(name, db));
        }

        /// <summary>Writes the dB of every bar of <paramref name="settings"/> through <paramref name="setParameter"/> (name, dB).</summary>
        public static void Apply(GameSettings settings, System.Func<string, float, bool> setParameter)
        {
            foreach (VolumeGroup g in System.Enum.GetValues(typeof(VolumeGroup)))
                setParameter(MixerParameters.Of(g), VolumeMath.PercentToDb(settings.Volume(g)));
        }

        private void Awake()
        {
            _config = AudioRoutes.Config;
            _settings = GameSettings.Shared;
            _settings.Changed += Refresh;
            Refresh();
        }

        // A mixer ignores SetFloat before its first update in some Unity versions, so apply again once it is running.
        private void Start() => Refresh();

        private void OnDestroy()
        {
            if (_settings != null) _settings.Changed -= Refresh;
        }

        private void Refresh() => Apply(_config, _settings);
    }
}
