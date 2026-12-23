using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sightless.Calibration
{
    /// <summary>
    /// The Bootstrap scene's one job: load the main menu at once (DEV-17). The calibration of the first launch is behind Begin
    /// there (<see cref="Sightless.UI.Menu.MainMenuScreen"/>).
    /// </summary>
    public sealed class BootstrapLoader : MonoBehaviour
    {
        [Tooltip("Scene loaded at the start (it is in the build settings).")]
        [SerializeField] private string nextScene = Sightless.UI.Menu.MainMenuScreen.SCENE;

        /// <summary>Scene that loads next.</summary>
        public string NextScene => nextScene;

        private void Start() => SceneManager.LoadScene(nextScene);
    }
}
