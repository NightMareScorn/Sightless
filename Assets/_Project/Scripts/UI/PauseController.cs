using System;
using Sightless.Core.Timing;
using Sightless.Input;
using Sightless.Player;
using Sightless.World;
using UnityEngine;

namespace Sightless.UI
{
    /// <summary>
    /// Freezes the game while it is paused (DEV-11; <see cref="GameplayCursorLock"/> owns the pause state, Esc / Start toggle
    /// it, the pause menu sets it). While paused: <c>Time.timeScale</c> is 0 (movement, animation, physics, camera), the
    /// <see cref="GamePause"/> clocks stand still (every attack, beat and dialogue line on the dsp or unscaled clock), and
    /// <c>AudioListener.pause</c> holds the game's sounds (menu sounds set <c>ignoreListenerPause</c>). After the resume
    /// everything goes on from where it stopped. Also keeps Esc from pausing while the Disciple is dead or being moved, a
    /// fade is on screen or the Shrine teleport runs.
    /// <para>
    /// <see cref="InputReader"/> adds it next to the <see cref="GameplayCursorLock"/>, so every scene with player input has it.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PauseController : MonoBehaviour
    {
        private GameplayCursorLock _cursor;
        private Func<bool> _block;
        private PlayerHealth _health;
        private ShrineTeleporter _teleporter;
        private ScreenFader _fader;
        private float _timeScaleBefore = 1f;
        private bool _frozen;

        /// <summary>True while the game is frozen by this component.</summary>
        public bool IsFrozen => _frozen;

        /// <summary>
        /// True when Esc must not pause now: the Disciple is dead or being moved back to SafeGround, the screen is fading
        /// (the intro, the wake, the boss door) or the Shrine teleport runs.
        /// </summary>
        public static bool IsPauseBlocked(bool playing, bool teleporting, float screenDarkness) =>
            !playing || teleporting || screenDarkness > 0f;

        /// <summary>Freezes or unfreezes the game (the pause state changed; tests call it).</summary>
        public void Apply(bool paused)
        {
            if (paused == _frozen) return;
            _frozen = paused;
            if (paused)
            {
                _timeScaleBefore = Time.timeScale > 0f ? Time.timeScale : 1f;
                GamePause.Set(true);
                Time.timeScale = 0f;
                AudioListener.pause = true;
            }
            else
            {
                GamePause.Set(false);
                Time.timeScale = _timeScaleBefore;
                AudioListener.pause = false;
            }
        }

        private void Awake()
        {
            _block = () => IsPauseBlocked(_health == null || _health.IsPlaying,
                _teleporter != null && _teleporter.IsTeleporting, _fader != null ? _fader.Darkness : 0f);
        }

        private void OnEnable()
        {
            if (!TryGetComponent(out _cursor))
            {
                enabled = false;
                return;
            }
            _cursor.PausedChanged += Apply;
            _cursor.AddPauseBlock(_block);
            if (_cursor.Paused) Apply(true);
        }

        private void Start()
        {
            _health = FindFirstObjectByType<PlayerHealth>();
            _teleporter = FindFirstObjectByType<ShrineTeleporter>();
            _fader = FindFirstObjectByType<ScreenFader>();
        }

        private void OnDisable()
        {
            if (_cursor == null) return;
            _cursor.PausedChanged -= Apply;
            _cursor.RemovePauseBlock(_block);
            Apply(false);
        }
    }
}
