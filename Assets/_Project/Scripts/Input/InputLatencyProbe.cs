using System;
using System.Globalization;
using Sightless.Core.Timing;
using Sightless.Input.Diagnostics;
using UnityEngine;

namespace Sightless.Input
{
    /// <summary>
    /// DEV-04 debug tool: plays a metronome tick scheduled with <c>AudioSource.PlayScheduled</c>
    /// on the DSP timeline (the same path tells use, tech doc §2.1 and §3 "3.4 Mix") and,
    /// on every Parry press, logs Δ = pressTime − nearest tick in ms (positive = late) with a
    /// running mean and standard deviation. A stable Δ (small SD, mean that does not drift)
    /// shows that input timestamps and audio share one clock. The mean is roughly the
    /// system's audio-output + input latency, i.e. what audio calibration will subtract.
    /// Interact resets the statistics. Diagnostics only; not part of the game.
    /// </summary>
    public sealed class InputLatencyProbe : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Input source. If empty, an InputReader on this GameObject is used.")]
        [SerializeField] private InputReader reader;

        [Tooltip("Shared clock. If empty, a DspGameClock on this GameObject is used.")]
        [SerializeField] private DspGameClock clock;

        [Header("Metronome")]
        [Tooltip("Tempo in beats per minute.")]
        [SerializeField, Range(30f, 240f)] private float bpm = 100f;

        [Tooltip("Every Nth tick is accented (higher pitch).")]
        [SerializeField, Min(1)] private int beatsPerBar = 4;

        [Tooltip("Delay before the first tick, seconds.")]
        [SerializeField, Min(0.1f)] private float startDelaySeconds = 1f;

        [Tooltip("How far ahead ticks are handed to PlayScheduled, seconds. Clamped below one beat.")]
        [SerializeField, Range(0.02f, 0.2f)] private float scheduleAheadSeconds = 0.1f;

        [Header("Click sound")]
        [SerializeField, Min(50f)] private float tickFrequencyHz = 1500f;
        [SerializeField, Min(50f)] private float accentFrequencyHz = 2500f;
        [SerializeField, Range(0.005f, 0.1f)] private float clickDurationSeconds = 0.03f;
        [SerializeField, Range(0f, 1f)] private float clickVolume = 0.8f;

        [Header("Statistics")]
        [Tooltip("Presses further than this from the nearest tick are logged but kept out of mean/SD (stray presses). Milliseconds.")]
        [SerializeField, Min(1f)] private float outlierRejectMs = 150f;

        [Tooltip("Draw the on-screen readout.")]
        [SerializeField] private bool showOverlay = true;

        private const float OVERLAY_REFRESH_SECONDS = 0.25f;

        private readonly AudioSource[] _sources = new AudioSource[2];
        private readonly RunningStats _stats = new RunningStats();
        private AudioClip _tickClip;
        private AudioClip _accentClip;
        private double _period;
        private double _firstTick;
        private long _nextTickIndex;
        private int _nextSource;
        private bool _running;
        private double _lastDeltaMs;
        private int _rejected;
        private string _bufferInfo = string.Empty;
        private string _overlay = string.Empty;
        private float _nextOverlayRefresh;

        /// <summary>Statistics of accepted Δ values, milliseconds.</summary>
        public RunningStats Stats => _stats;

        /// <summary>Clears the statistics.</summary>
        public void ResetStats()
        {
            _stats.Reset();
            _rejected = 0;
            Debug.Log("[InputLatencyProbe] statistics reset");
        }

        private void Awake()
        {
            if (reader == null) TryGetComponent(out reader);
            if (clock == null) TryGetComponent(out clock);
            if (reader == null || clock == null)
            {
                Debug.LogError($"{nameof(InputLatencyProbe)} on {name} needs an {nameof(InputReader)} and a {nameof(DspGameClock)}.", this);
                enabled = false;
                return;
            }

            int rate = AudioSettings.outputSampleRate;
            _tickClip = CreateClick("probe_tick", rate, tickFrequencyHz);
            _accentClip = CreateClick("probe_tick_accent", rate, accentFrequencyHz);
            for (int i = 0; i < _sources.Length; i++)
            {
                AudioSource source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 0f;
                _sources[i] = source;
            }

            AudioSettings.GetDSPBufferSize(out int bufferLength, out int numBuffers);
            _bufferInfo = string.Format(CultureInfo.InvariantCulture,
                "{0} Hz, DSP buffer {1} x {2} ({3:0.0} ms per buffer)",
                rate, bufferLength, numBuffers, rate > 0 ? 1000.0 * bufferLength / rate : 0.0);
        }

        private void OnEnable()
        {
            if (reader == null) return;
            reader.ParryPressed += OnParryPressed;
            reader.InteractPressed += ResetStats;
        }

        private void OnDisable()
        {
            if (reader == null) return;
            reader.ParryPressed -= OnParryPressed;
            reader.InteractPressed -= ResetStats;
        }

        private void Start()
        {
            _period = MetronomeMath.PeriodFromBpm(bpm);
            _firstTick = clock.Now + startDelaySeconds;
            _nextTickIndex = 0;
            _running = true;
            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "[InputLatencyProbe] {0:0.#} BPM, first tick at dsp {1:0.000} s. {2}. Press Parry on the beat; Interact resets.",
                bpm, _firstTick, _bufferInfo));
        }

        private void Update()
        {
            if (!_running) return;
            ScheduleTicks();
            RefreshOverlay(force: false);
        }

        private void OnDestroy()
        {
            if (_tickClip != null) Destroy(_tickClip);
            if (_accentClip != null) Destroy(_accentClip);
        }

        private void ScheduleTicks()
        {
            double now = clock.Now;
            double ahead = Math.Min(scheduleAheadSeconds, _period * 0.9);

            // After a hitch, skip ticks that are already in the past; stay on the grid.
            long earliest = MetronomeMath.FirstTickIndexAtOrAfter(now, _firstTick, _period);
            if (_nextTickIndex < earliest) _nextTickIndex = earliest;

            double tickTime = MetronomeMath.TickTime(_nextTickIndex, _firstTick, _period);
            while (tickTime <= now + ahead)
            {
                AudioSource source = _sources[_nextSource];
                source.clip = _nextTickIndex % beatsPerBar == 0 ? _accentClip : _tickClip;
                source.PlayScheduled(tickTime);
                _nextSource = (_nextSource + 1) % _sources.Length;
                _nextTickIndex++;
                tickTime = MetronomeMath.TickTime(_nextTickIndex, _firstTick, _period);
            }
        }

        private void OnParryPressed(double pressDsp)
        {
            if (!_running) return;

            long k = MetronomeMath.NearestTickIndex(pressDsp, _firstTick, _period);
            if (k < 0)
            {
                Debug.Log("[InputLatencyProbe] press before the first tick, ignored");
                return;
            }

            double deltaMs = (pressDsp - MetronomeMath.TickTime(k, _firstTick, _period)) * 1000.0;
            // Approximate: how long the event waited before reaching this callback.
            double ageMs = (clock.Now - pressDsp) * 1000.0;
            bool accepted = Math.Abs(deltaMs) <= outlierRejectMs;
            if (accepted)
            {
                _stats.Add(deltaMs);
                _lastDeltaMs = deltaMs;
            }
            else
            {
                _rejected++;
            }

            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "[InputLatencyProbe] Δ = {0:+0.0;-0.0;0.0} ms (tick #{1}){2} | n = {3}, mean = {4:+0.0;-0.0;0.0} ms, SD = {5:0.0} ms, " +
                "min/max = {6:0.0}/{7:0.0} | event age ≈ {8:0.0} ms, dspOffset = {9:0.0000} s",
                deltaMs, k, accepted ? string.Empty : " REJECTED", _stats.Count, _stats.Mean, _stats.StdDev,
                _stats.Min, _stats.Max, ageMs, clock.DspOffset));
            RefreshOverlay(force: true);
        }

        private void RefreshOverlay(bool force)
        {
            if (!showOverlay) return;
            if (!force && Time.unscaledTime < _nextOverlayRefresh) return;
            _nextOverlayRefresh = Time.unscaledTime + OVERLAY_REFRESH_SECONDS;

            _overlay = string.Format(CultureInfo.InvariantCulture,
                "INPUT LATENCY PROBE (DEV-04)  {0:0.#} BPM  -  press Parry on the beat, Interact resets\n" +
                "last Δ {1:+0.0;-0.0;0.0} ms   n {2}   mean {3:+0.0;-0.0;0.0} ms   SD {4:0.0} ms   rejected {5}\n" +
                "dspOffset {6:0.0000} s (raw {7:0.0000} s, resets {8})\n{9}",
                bpm, _lastDeltaMs, _stats.Count, _stats.Mean, _stats.StdDev, _rejected,
                clock.DspOffset, clock.LastRawOffset, clock.ResetCount, _bufferInfo);
        }

        private void OnGUI()
        {
            if (!showOverlay) return;
            GUI.Label(new Rect(12f, 12f, 900f, 90f), _overlay);
        }

        private AudioClip CreateClick(string clipName, int sampleRate, float frequencyHz)
        {
            float[] data = ClickWaveform.Generate(sampleRate, frequencyHz, clickDurationSeconds, clickVolume);
            AudioClip clip = AudioClip.Create(clipName, data.Length, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
