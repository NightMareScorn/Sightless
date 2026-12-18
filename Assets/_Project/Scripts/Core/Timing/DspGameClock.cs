using UnityEngine;

namespace Sightless.Core.Timing
{
    /// <summary>
    /// The shared game clock on the DSP timeline (tech doc §2.1, DEV-04).
    /// <see cref="Now"/> is <c>AudioSettings.dspTime</c>, the clock <c>AudioSource.PlayScheduled</c>
    /// uses, so a tell scheduled at T and a press judged against T share one timeline.
    /// <para>
    /// Input System event timestamps (<c>InputAction.CallbackContext.time</c>) live on the
    /// <c>Time.realtimeSinceStartupAsDouble</c> timeline. Every frame this component samples
    /// both clocks and smooths their difference with a sliding mean
    /// (<see cref="DspClockMapper"/>): <c>dspOffset = Smooth(dspTime − realtime)</c>.
    /// <see cref="InputTimeToDsp"/> then maps a press timestamp onto the DSP timeline.
    /// The headphone/audio latency from calibration is NOT subtracted here; the judge does
    /// that (<c>tInput − calibration.audioOffset</c>, GDD 2.4).
    /// </para>
    /// <para>Single-thread only: call from the main thread.</para>
    /// </summary>
    /// <example>
    /// <code>
    /// // Schedule a tell exactly at a DSP time:
    /// source.PlayScheduled(clock.Now + 0.5);
    /// // Map an input callback to the same timeline:
    /// double tPress = clock.InputTimeToDsp(ctx.time);
    /// </code>
    /// </example>
    [DefaultExecutionOrder(-1000)]
    [DisallowMultipleComponent]
    public sealed class DspGameClock : MonoBehaviour, IGameClock
    {
        [Tooltip("Frames averaged when smoothing the dsp/realtime offset (tech doc §2.1). 120 ≈ 2 s at 60 fps.")]
        [SerializeField, Min(1)] private int smoothingWindowFrames = DspClockMapper.DEFAULT_WINDOW_SIZE;

        [Tooltip("If the raw offset jumps further than this from the estimate (audio device reset), smoothing restarts. Milliseconds.")]
        [SerializeField, Min(1f)] private float resetThresholdMs = (float)(DspClockMapper.DEFAULT_RESET_THRESHOLD_SECONDS * 1000.0);

        private DspClockMapper _mapper;

        /// <summary>
        /// Current game time on the DSP timeline: <c>AudioSettings.dspTime</c> minus the time the game spent paused, so it
        /// stands still in a pause and goes on from there (<see cref="GamePause"/>).
        /// </summary>
        public double Now => GamePause.GameDsp(AudioSettings.dspTime);

        /// <summary>The raw <c>AudioSettings.dspTime</c>, which runs on while paused (calibration, menus).</summary>
        public double RawNow => AudioSettings.dspTime;

        /// <summary>The raw dsp time of the game time <paramref name="gameTime"/> (<c>PlayScheduled</c>).</summary>
        public double ToDspTime(double gameTime) => GamePause.RawDsp(gameTime);

        /// <summary>The raw dsp time of a press time that <see cref="InputTimeToDsp"/> gave (it is on the game timeline).</summary>
        public double ToRaw(double gameTime) => GamePause.RawDsp(gameTime);

        /// <summary>Smoothed <c>dspTime − realtimeSinceStartup</c>, seconds.</summary>
        public double DspOffset => Mapper.Offset;

        /// <summary>Unsmoothed offset of the latest sample, seconds (diagnostics).</summary>
        public double LastRawOffset => Mapper.LastRawOffset;

        /// <summary>How many times smoothing restarted because the offset jumped (diagnostics).</summary>
        public int ResetCount => Mapper.ResetCount;

        private DspClockMapper Mapper => _mapper ??= new DspClockMapper(
            Mathf.Max(1, smoothingWindowFrames), Mathf.Max(1f, resetThresholdMs) / 1000.0);

        /// <summary>
        /// Converts a timestamp on the <c>Time.realtimeSinceStartupAsDouble</c> timeline
        /// (e.g. <c>InputAction.CallbackContext.time</c>) to game DSP seconds (the timeline of <see cref="Now"/>, without the
        /// time spent paused; <see cref="ToRaw"/> gives the raw dsp time).
        /// </summary>
        public double InputTimeToDsp(double realtimeSeconds)
        {
            if (!Mapper.HasSamples) Sample();
            return Mapper.ToDsp(realtimeSeconds) - GamePause.PausedDspTotal;
        }

        private void Awake()
        {
            AudioSettings.OnAudioConfigurationChanged += OnAudioConfigurationChanged;
            Sample();
        }

        private void OnDestroy()
        {
            AudioSettings.OnAudioConfigurationChanged -= OnAudioConfigurationChanged;
        }

        private void Update() => Sample();

        private void Sample() => Mapper.AddSample(AudioSettings.dspTime, Time.realtimeSinceStartupAsDouble);

        private void OnAudioConfigurationChanged(bool deviceWasChanged) => Mapper.Reset();
    }
}
