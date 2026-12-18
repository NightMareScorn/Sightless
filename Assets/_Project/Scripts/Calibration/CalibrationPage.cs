using System;
using Sightless.Core.Timing;
using Sightless.UI.Menu;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Sightless.Calibration
{
    /// <summary>
    /// The calibration (GDD 3.4, DEV-11) as a page of a <see cref="MenuHost"/>: opened from Settings or the pause menu (the page
    /// closes back to it) and by the Bootstrap on the first launch. Draws a <see cref="CalibrationFlow"/>, feeds it A / D, the
    /// menu keys and the presses of J, K, Space and the mouse buttons stamped with the same
    /// <see cref="DspGameClock.InputTimeToDsp"/> path as combat, and runs on the raw dsp clock, so it also runs in a paused game.
    /// </summary>
    public sealed class CalibrationPage : IMenuPage, IMenuSoundControl
    {
        private readonly Sightless.Settings.GameSettings _settings;
        private readonly DspGameClock _clock;
        private readonly Action<bool> _onFinished;
        private MenuHost _host;
        private CalibrationFlow _flow;
        private CalibrationAudio _audio;
        private InputAction _press;
        private int _drawnRevision = -1;

        /// <summary>
        /// Creates the page. <paramref name="clock"/> is the shared clock (its input mapping and raw dsp time).
        /// <paramref name="onFinished"/> gets true when the calibration was skipped (the page has closed itself by then).
        /// </summary>
        public CalibrationPage(Sightless.Settings.GameSettings settings, DspGameClock clock, Action<bool> onFinished = null)
        {
            _settings = settings;
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _onFinished = onFinished;
        }

        /// <summary>The flow (valid while the page is open).</summary>
        public CalibrationFlow Flow => _flow;

        /// <summary>True in the prompts; the bells and the ticks play without the menu sounds on top.</summary>
        public bool PlaysMenuSounds => _flow == null || _flow.State == CalibrationState.SwapPrompt
                                       || _flow.State == CalibrationState.LatencyResult;

        /// <inheritdoc />
        public void Enter(MenuHost host)
        {
            _host = host;
            if (_flow != null) // back from a page opened over it: not used today, drawn again
            {
                Redraw();
                return;
            }
            _audio = new CalibrationAudio(host.transform, MenuSoundsConfig.Load());
            _flow = new CalibrationFlow(_settings, _audio);
            _flow.Finished += OnFinished;
            _press = new InputAction("CalibrationPress", InputActionType.Button);
            foreach (string path in new[] { "<Keyboard>/j", "<Keyboard>/k", "<Keyboard>/space", "<Mouse>/leftButton", "<Mouse>/rightButton" })
                _press.AddBinding(path);
            _press.performed += OnPress;
            _press.Enable();
            _flow.Start(_clock.RawNow);
            Redraw();
        }

        // The press timestamp goes through the clock exactly as in combat, then back to the raw dsp time the ticks use.
        private void OnPress(InputAction.CallbackContext ctx) =>
            _flow?.ActionPressed(_clock.ToRaw(_clock.InputTimeToDsp(ctx.time)));

        /// <inheritdoc />
        public void Move(int x, int y)
        {
            if (_flow == null) return;
            if (_flow.State == CalibrationState.BellWait)
            {
                if (x != 0) _flow.Answer(x < 0 ? BellSide.Left : BellSide.Right);
            }
            else if (y != 0)
            {
                _flow.Move(y);
            }
        }

        /// <inheritdoc />
        public void Confirm() => _flow?.Confirm();

        /// <inheritdoc />
        public void Back() => _flow?.Skip();

        /// <inheritdoc />
        public void Tick(float unscaledDeltaTime)
        {
            if (_flow == null || _flow.IsFinished) return;
            _flow.Tick(_clock.RawNow);
            if (_flow.Revision != _drawnRevision) Redraw();
        }

        /// <inheritdoc />
        public void Exit()
        {
            if (_press != null)
            {
                _press.performed -= OnPress;
                _press.Disable();
                _press.Dispose();
                _press = null;
            }
            _audio?.StopAll();
        }

        private void OnFinished(bool skipped)
        {
            _onFinished?.Invoke(skipped);
            _host.Pop();
        }

        private void Redraw()
        {
            _drawnRevision = _flow.Revision;
            _host.Screen.Show(_flow.Title, _flow.Body, _flow.Lines, _flow.Hint);
        }
    }
}
