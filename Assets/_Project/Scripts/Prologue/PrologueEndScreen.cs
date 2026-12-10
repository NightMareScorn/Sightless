using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Sightless.Prologue
{
    /// <summary>
    /// The black screen of beat 8 and the end of the Prologue (LD-01 spec E beat 8, spec G). <see cref="FadeToBlack"/> fades a
    /// full-screen black image in (unscaled time); the System lines P8-04 / P8-05 are drawn above it by the dialogue view.
    /// <see cref="ShowEnd"/> loads <see cref="NextScene"/> when one is set; while it is empty (the Hub is DEV-12) it stays
    /// black with a small temporary line and R plays the Prologue again from the start.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PrologueEndScreen : MonoBehaviour
    {
        [Tooltip("Scene loaded after P8-05. Empty until the Hub exists (DEV-12).")]
        [SerializeField] private string nextScene = string.Empty;
        [Tooltip("Full-screen black image.")]
        [SerializeField] private Image black;
        [Tooltip("The temporary end line (not dialogue).")]
        [SerializeField] private Text endText;
        [SerializeField] private string endMessage = "Prologue complete — Hub not built yet (DEV-12)\nR: play again";

        private float _fadeStart = float.NaN;
        private float _fadeSeconds = 1f;
        private bool _ended;

        /// <summary>Scene loaded after the Prologue (empty: the temporary end screen).</summary>
        public string NextScene => nextScene;
        /// <summary>True after <see cref="ShowEnd"/>.</summary>
        public bool IsEnded => _ended;
        /// <summary>Current black alpha, 0..1.</summary>
        public float BlackAlpha => black != null ? black.color.a : 0f;

        private void Awake() => Clear();

        /// <summary>Starts fading to black over <paramref name="seconds"/>.</summary>
        public void FadeToBlack(float seconds)
        {
            _fadeStart = Time.unscaledTime;
            _fadeSeconds = Mathf.Max(0.01f, seconds);
            if (black != null) black.gameObject.SetActive(true);
        }

        /// <summary>The Prologue is over: next scene, or the temporary end line.</summary>
        public void ShowEnd()
        {
            _ended = true;
            if (!string.IsNullOrEmpty(nextScene))
            {
                SceneManager.LoadScene(nextScene);
                return;
            }
            _fadeStart = float.NaN;
            if (black != null) black.gameObject.SetActive(true);
            SetAlpha(1f);
            if (endText != null)
            {
                endText.text = endMessage;
                endText.gameObject.SetActive(true);
            }
        }

        /// <summary>Back to a clear screen (debug jump).</summary>
        public void Clear()
        {
            _fadeStart = float.NaN;
            _ended = false;
            SetAlpha(0f);
            if (black != null) black.gameObject.SetActive(false);
            if (endText != null) endText.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!float.IsNaN(_fadeStart)) SetAlpha(Mathf.Clamp01((Time.unscaledTime - _fadeStart) / _fadeSeconds));
            if (!_ended) return;
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.rKey.wasPressedThisFrame) SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void SetAlpha(float a)
        {
            if (black == null) return;
            Color c = black.color;
            c.a = a;
            black.color = c;
        }
    }
}
