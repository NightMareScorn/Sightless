using Sightless.Core.Timing;
using Sightless.Settings;
using Sightless.UI.Menu;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sightless.Calibration
{
    /// <summary>
    /// The Bootstrap scene's one job (DEV-11): on the first launch, when the saved "calibrated" flag is not set, show the
    /// calibration (every step can be skipped, which also sets the flag), then load the first scene; on any later launch load it
    /// at once. DEV-17 puts the main menu between the two.
    /// </summary>
    public sealed class BootstrapLoader : MonoBehaviour
    {
        [Tooltip("Scene loaded when the calibration is over or not needed (it is in the build settings).")]
        [SerializeField] private string nextScene = "Prologue";

        private MenuHost _host;

        /// <summary>True when the calibration has to be shown before <see cref="NextScene"/>.</summary>
        public static bool NeedsCalibration(GameSettings settings) => !settings.Calibrated;

        /// <summary>Scene that loads next.</summary>
        public string NextScene => nextScene;

        private void Start()
        {
            GameSettings settings = GameSettings.Shared;
            if (!NeedsCalibration(settings))
            {
                Load();
                return;
            }
            var clock = gameObject.AddComponent<DspGameClock>();
            _host = MenuHost.Create(transform);
            _host.Closed += Load;
            _host.Open(new CalibrationPage(settings, clock));
        }

        private void Load()
        {
            if (_host != null) _host.Closed -= Load;
            SceneManager.LoadScene(nextScene);
        }
    }
}
