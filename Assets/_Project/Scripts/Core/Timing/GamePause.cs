using System;
using UnityEngine;

namespace Sightless.Core.Timing
{
    /// <summary>
    /// The pause of the game (DEV-11): one place that knows whether the game is paused and how much time was spent paused,
    /// on the two clocks that run on while <c>Time.timeScale</c> is 0. A paused game is frozen exactly: after the resume the
    /// game clock carries on from where it stopped, so no attack, dialogue line or beat moves while the menu is open.
    /// <list type="bullet">
    /// <item><see cref="GameDsp"/>: the dsp clock the combat uses (<see cref="DspGameClock.Now"/>) minus the time spent paused.
    /// <see cref="RawDsp"/> converts back for <c>AudioSource.PlayScheduled</c>.</item>
    /// <item><see cref="UnscaledNow"/>: <c>Time.unscaledTimeAsDouble</c> minus the time spent paused (dialogue timers).</item>
    /// </list>
    /// Whoever pauses (the PauseController) calls <see cref="Set"/>; the audio scheduler and the clock read it.
    /// </summary>
    public static class GamePause
    {
        private static Func<double> _dspSource = () => AudioSettings.dspTime;
        private static Func<double> _unscaledSource = () => Time.unscaledTimeAsDouble;
        private static bool _paused;
        private static double _dspSince, _dspTotal;
        private static double _unscaledSince, _unscaledTotal;

        /// <summary>True while paused.</summary>
        public static bool IsPaused => _paused;

        /// <summary>Raised after the pause state changed (the times are already updated); the argument is the new state.</summary>
        public static event Action<bool> Changed;

        /// <summary>Total dsp seconds spent paused before the current pause (the part <see cref="RawDsp"/> adds back).</summary>
        public static double PausedDspTotal => _dspTotal;

        /// <summary>Unscaled time without the time spent paused: stands still while paused.</summary>
        public static double UnscaledNow => (_paused ? _unscaledSince : _unscaledSource()) - _unscaledTotal;

        /// <summary>The game's dsp time for the raw dsp time <paramref name="rawDsp"/>: stands still while paused.</summary>
        public static double GameDsp(double rawDsp) => (_paused ? _dspSince : rawDsp) - _dspTotal;

        /// <summary>The raw dsp time (what <c>PlayScheduled</c> takes) of the game dsp time <paramref name="gameDsp"/>.</summary>
        public static double RawDsp(double gameDsp) => gameDsp + _dspTotal;

        /// <summary>Pauses or resumes. Does nothing when the state is already <paramref name="paused"/>.</summary>
        public static void Set(bool paused)
        {
            if (_paused == paused) return;
            if (paused)
            {
                _dspSince = _dspSource();
                _unscaledSince = _unscaledSource();
            }
            else
            {
                _dspTotal += _dspSource() - _dspSince;
                _unscaledTotal += _unscaledSource() - _unscaledSince;
            }
            _paused = paused;
            Changed?.Invoke(paused);
        }

        /// <summary>Forgets everything (a new run, tests) and uses <paramref name="dsp"/> / <paramref name="unscaled"/> as the time sources (null = the real ones).</summary>
        public static void Reset(Func<double> dsp = null, Func<double> unscaled = null)
        {
            _paused = false;
            _dspSince = _dspTotal = _unscaledSince = _unscaledTotal = 0.0;
            _dspSource = dsp ?? (() => AudioSettings.dspTime);
            _unscaledSource = unscaled ?? (() => Time.unscaledTimeAsDouble);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Reset();
            Changed = null;
        }
    }
}
