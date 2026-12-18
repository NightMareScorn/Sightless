using Sightless.Settings;
using UnityEngine;

namespace Sightless.Calibration
{
    /// <summary>
    /// The sources of the calibration: one for the bells and four taking turns for the ticks (each tick is
    /// <c>PlayScheduled</c> on the dsp clock, like a tell). They play in a paused game (<c>ignoreListenerPause</c>) and go to
    /// the Master group directly, so the Master volume applies and nothing else does.
    /// </summary>
    public sealed class CalibrationAudio : ICalibrationAudio
    {
        private const int TICK_VOICES = 4;
        private readonly MenuSoundsConfig _sounds;
        private readonly AudioSource _bell;
        private readonly AudioSource[] _ticks = new AudioSource[TICK_VOICES];
        private int _next;

        /// <summary>Makes the sources under <paramref name="parent"/>.</summary>
        public CalibrationAudio(Transform parent, MenuSoundsConfig sounds)
        {
            _sounds = sounds;
            _bell = MakeSource(parent, "Calibration bell");
            for (int i = 0; i < TICK_VOICES; i++) _ticks[i] = MakeSource(parent, "Calibration tick " + i);
        }

        private static AudioSource MakeSource(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = false;
            s.spatialBlend = 0f;
            s.ignoreListenerPause = true;
            s.outputAudioMixerGroup = AudioRoutes.Master;
            return s;
        }

        /// <inheritdoc />
        public void PlayBell(float pan)
        {
            if (_sounds == null || _sounds.CalibBell == null) return;
            _bell.panStereo = Mathf.Clamp(pan, -1f, 1f);
            _bell.PlayOneShot(_sounds.CalibBell);
        }

        /// <inheritdoc />
        public void PlayFeedback()
        {
            if (_sounds == null || _sounds.UiConfirm == null) return;
            _bell.panStereo = 0f;
            _bell.PlayOneShot(_sounds.UiConfirm);
        }

        /// <inheritdoc />
        public void ScheduleTick(double dspTime, bool countIn)
        {
            AudioClip clip = _sounds != null ? (countIn ? _sounds.CalibCountIn : _sounds.CalibTick) : null;
            if (clip == null) return;
            AudioSource s = _ticks[_next];
            _next = (_next + 1) % TICK_VOICES;
            s.Stop();
            s.clip = clip;
            s.panStereo = 0f;
            s.PlayScheduled(dspTime);
        }

        /// <inheritdoc />
        public void StopAll()
        {
            _bell.Stop();
            foreach (AudioSource s in _ticks) s.Stop();
        }
    }
}
