using System.Collections.Generic;
using Sightless.Core;
using Sightless.Core.Timing;
using Sightless.Settings;
using UnityEngine;
using UnityEngine.Audio;

namespace Sightless.Audio
{
    /// <summary>Handle to a cue given to <see cref="AudioCueScheduler"/>. Default value = invalid.</summary>
    public readonly struct ScheduledCue
    {
        /// <summary>Unique id (0 = invalid).</summary>
        public readonly int Id;
        /// <summary>Start time on the game clock (dsp seconds).</summary>
        public readonly double StartTime;

        internal ScheduledCue(int id, double startTime)
        {
            Id = id;
            StartTime = startTime;
        }

        /// <summary>True for a handle returned by the scheduler.</summary>
        public bool IsValid => Id != 0;
    }

    /// <summary>
    /// Which mixer group a cue goes through (AUD-04). The hit muffle low-passes <see cref="Effects"/> (and Music, Ambience and
    /// TextSounds) but never <see cref="Tells"/>, so the next attack tell and the hit sound stay clear.
    /// </summary>
    public enum CueRoute
    {
        /// <summary>Everything in Combat that is muffled by a hit: presence, results, player and world cues.</summary>
        Effects = 0,
        /// <summary>Attack tells and the hit sound: never muffled.</summary>
        Tells = 1,
        /// <summary>Tell 1 and Tell 2, routed to Tells and eligible for ambience ducking.</summary>
        AttackTell = 2,
    }

    /// <summary>
    /// Plays cues at exact times on the dsp timeline with <see cref="AudioSource.PlayScheduled"/>
    /// (tech doc §2.1, §2.2 "AudioCueScheduler", §3 "3.4 Mix": every tell is PlayScheduled on dspTime).
    /// Owns a pool of 2D voices (spatialBlend = 0) with panStereo and an AudioLowPassFilter (tech doc §3
    /// "3.3"). Each scheduled cue takes its own voice, because a second PlayScheduled on the same
    /// AudioSource replaces the first.
    ///
    /// The game clock and AudioSettings.dspTime are the same timeline (<see cref="DspGameClock"/>), so times from
    /// the clock are passed to PlayScheduled unchanged.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AudioCueScheduler : MonoBehaviour
    {
        private const float UNFILTERED_HZ = 22000f;
        private const double END_MARGIN_SECONDS = 0.05;

        [Tooltip("Voices created up front.")]
        [SerializeField, Min(1)] private int initialVoices = 8;
        [Tooltip("Hard cap. When all are busy the voice that finishes first is stolen (logged).")]
        [SerializeField, Min(1)] private int maxVoices = 24;
        [Tooltip("Warn when a cue is scheduled less than this far ahead (s): PlayScheduled needs a little headroom.")]
        [SerializeField, Min(0f)] private float lateWarningSeconds = 0.0f;

        private sealed class Voice
        {
            public AudioSource Source;
            public AudioLowPassFilter Filter;
            public int CueId;
            public double StartTime;
            public double EndTime;
            public double AudibleEndTime;
            public bool Deferred; // stopped by a pause before it started; re-scheduled on resume
            public CueRoute Route = (CueRoute)(-1); // the group the source is set to now
        }

        private readonly List<Voice> _voices = new List<Voice>();
        private IGameClock _clock;
        private int _nextId = 1;

        /// <summary>Clock used for "now". Defaults to raw AudioSettings.dspTime until <see cref="SetClock"/>.</summary>
        public IGameClock Clock => _clock ??= new AudioDspClock();

        /// <summary>Whether at least one attack tell is sounding on the shared game clock.</summary>
        public bool IsAttackTellSounding
        {
            get
            {
                double now = Clock.Now;
                foreach (Voice voice in _voices)
                    if (voice.CueId != 0 && !voice.Deferred && voice.Route == CueRoute.AttackTell
                        && now >= voice.StartTime && now < voice.AudibleEndTime)
                        return true;
                return false;
            }
        }

        /// <summary>Number of voices currently scheduled or playing.</summary>
        public int BusyVoiceCount
        {
            get
            {
                double now = Clock.Now;
                int n = 0;
                foreach (Voice v in _voices) if (IsBusy(v, now)) n++;
                return n;
            }
        }

        /// <summary>Injects the shared game clock (call before scheduling).</summary>
        public void SetClock(IGameClock clock) => _clock = clock;

        /// <summary>Cues stopped by the pause that wait to be scheduled again on resume.</summary>
        public int DeferredCount
        {
            get
            {
                int n = 0;
                foreach (Voice v in _voices) if (v.Deferred) n++;
                return n;
            }
        }

        private void OnEnable() => GamePause.Changed += OnGamePauseChanged;

        private void OnDisable() => GamePause.Changed -= OnGamePauseChanged;

        /// <summary>
        /// The game was paused or resumed (<see cref="GamePause.Changed"/>). The listener pause holds what is sounding; a cue
        /// not started yet is stopped, because its dsp start time would pass during the pause, and is scheduled again on
        /// resume at the same game time (the clock has stood still, so it keeps its place in the rhythm).
        /// </summary>
        public void OnGamePauseChanged(bool paused)
        {
            double now = Clock.Now;
            foreach (Voice v in _voices)
            {
                if (paused)
                {
                    if (v.CueId == 0 || v.StartTime <= now || v.Source.clip == null) continue;
                    v.Source.Stop(); // also cancels the pending PlayScheduled
                    v.Deferred = true;
                }
                else if (v.Deferred)
                {
                    v.Deferred = false;
                    v.Source.PlayScheduled(Clock.ToDspTime(v.StartTime));
                }
            }
        }
        private void Awake()
        {
            for (int i = _voices.Count; i < initialVoices; i++) CreateVoice();
        }

        /// <summary>
        /// Schedules <paramref name="clip"/> to start exactly at <paramref name="startTime"/> (game clock = dsp time).
        /// Returns an invalid handle if the clip is null.
        /// A scheduled cue is a tell by default (<see cref="CueRoute.Tells"/>); pass <see cref="CueRoute.Effects"/> for another
        /// timed sound (the heartbeat).
        /// </summary>
        public ScheduledCue Schedule(AudioClip clip, double startTime, in CueMix mix, CueRoute route = CueRoute.AttackTell)
        {
            if (clip == null) return default;
            double now = Clock.Now;
            if (startTime < now + lateWarningSeconds)
                Debug.LogWarning($"[AudioCueScheduler] '{clip.name}' scheduled {(now - startTime) * 1000.0:0} ms late; it plays as soon as possible.", this);

            Voice v = AcquireVoice(now);
            Apply(v, clip, mix, route);
            if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
            v.Source.PlayScheduled(Clock.ToDspTime(startTime));

            v.CueId = _nextId++;
            v.StartTime = startTime;
            v.AudibleEndTime = startTime + clip.length / Mathf.Max(Mathf.Abs(mix.Pitch), 0.01f);
            v.EndTime = v.AudibleEndTime + END_MARGIN_SECONDS;
            return new ScheduledCue(v.CueId, startTime);
        }

        /// <summary>
        /// Plays a reactive cue immediately (result sounds of GDD 3.5). Not for tells: tells are always
        /// scheduled ahead with <see cref="Schedule"/>.
        /// </summary>
        public ScheduledCue PlayNow(AudioClip clip, in CueMix mix, CueRoute route = CueRoute.Effects)
        {
            if (clip == null) return default;
            double now = Clock.Now;
            Voice v = AcquireVoice(now);
            Apply(v, clip, mix, route);
            v.Source.Play();
            v.CueId = _nextId++;
            v.StartTime = now;
            v.EndTime = now + clip.length / Mathf.Max(Mathf.Abs(mix.Pitch), 0.01f) + END_MARGIN_SECONDS;
            return new ScheduledCue(v.CueId, now);
        }

        /// <summary>
        /// Plays a reactive cue <paramref name="delaySeconds"/> from now: the later layers of a result
        /// sound (the ring and the sparks of a Perfect, GDD 3.5). Returns an invalid handle if the
        /// clip is null.
        /// </summary>
        public ScheduledCue PlayAfter(AudioClip clip, double delaySeconds, in CueMix mix, CueRoute route = CueRoute.Effects)
        {
            if (clip == null) return default;
            if (delaySeconds <= 0.0) return PlayNow(clip, mix, route);
            double now = Clock.Now;
            double start = now + delaySeconds;
            Voice v = AcquireVoice(now);
            Apply(v, clip, mix, route);
            if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
            v.Source.PlayScheduled(Clock.ToDspTime(start));
            v.CueId = _nextId++;
            v.StartTime = start;
            v.EndTime = start + clip.length / Mathf.Max(Mathf.Abs(mix.Pitch), 0.01f) + END_MARGIN_SECONDS;
            return new ScheduledCue(v.CueId, start);
        }

        /// <summary>
        /// Cancels a cue that has not started yet (e.g. the enemy was staggered before Tell 2).
        /// Returns false if it already started, finished or the handle is invalid. A cue already
        /// sounding is left alone so a tell is never cut off mid-sound.
        /// </summary>
        public bool Cancel(ScheduledCue cue)
        {
            if (!cue.IsValid) return false;
            double now = Clock.Now;
            foreach (Voice v in _voices)
            {
                if (v.CueId != cue.Id) continue;
                if (now >= v.StartTime) return false;
                v.Source.Stop(); // also cancels a pending PlayScheduled
                v.EndTime = 0.0;
                v.CueId = 0;
                v.Deferred = false;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Changes the pan of a cue that is scheduled or sounding (the reflected darts slide from the centre to
        /// the thrower, DEV-07). Returns false when the cue has finished or the handle is invalid.
        /// </summary>
        public bool SetPan(ScheduledCue cue, float pan)
        {
            Voice v = Find(cue);
            if (v == null) return false;
            v.Source.panStereo = SourcePan(pan);
            return true;
        }

        /// <summary>Pan of a scheduled or sounding cue, or null when it has finished or the handle is invalid.</summary>
        public float? PanOf(ScheduledCue cue)
        {
            Voice v = Find(cue);
            return v != null ? SourcePan(v.Source.panStereo) : (float?)null; // the swap is its own inverse
        }

        private Voice Find(ScheduledCue cue)
        {
            if (!cue.IsValid) return null;
            double now = Clock.Now;
            foreach (Voice v in _voices)
                if (v.CueId == cue.Id && IsBusy(v, now)) return v;
            return null;
        }

        /// <summary>Stops every voice immediately.</summary>
        public void StopAll()
        {
            foreach (Voice v in _voices)
            {
                v.Source.Stop();
                v.EndTime = 0.0;
                v.CueId = 0;
                v.Deferred = false;
            }
        }

        /// <summary>Fallback when no clock is injected: the same dsp timeline, read directly.</summary>
        private sealed class AudioDspClock : IGameClock
        {
            public double Now => AudioSettings.dspTime;
        }

        private static bool IsBusy(Voice v, double now) => now < v.EndTime;

        private Voice AcquireVoice(double now)
        {
            Voice soonest = null;
            foreach (Voice v in _voices)
            {
                if (!IsBusy(v, now)) return v;
                if (soonest == null || v.EndTime < soonest.EndTime) soonest = v;
            }

            if (_voices.Count < maxVoices) return CreateVoice();

            Debug.LogWarning($"[AudioCueScheduler] all {maxVoices} voices busy; stealing one.", this);
            soonest.Source.Stop();
            return soonest;
        }

        private Voice CreateVoice()
        {
            var go = new GameObject($"Voice {_voices.Count:00}");
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f; // 2D: direction comes from panStereo (tech doc §3)
            source.outputAudioMixerGroup = GroupOf(CueRoute.Effects);
            var filter = go.AddComponent<AudioLowPassFilter>();
            filter.cutoffFrequency = UNFILTERED_HZ;
            var v = new Voice { Source = source, Filter = filter, Route = CueRoute.Effects };
            _voices.Add(v);
            return v;
        }

        /// <summary>
        /// The pan an AudioSource gets for the pan the game means: inverted while "Swap left/right channels" is on
        /// (DEV-11). The one place enemy cues, results and player sounds take the swap; the Teapot's loop does it itself.
        /// </summary>
        private static float SourcePan(float pan) =>
            PanSwap.Apply(Mathf.Clamp(pan, -1f, 1f), GameSettings.Shared.SwapChannels);

        /// <summary>The mixer group of <paramref name="route"/>: Tells, or Effects (null without a mixer config).</summary>
        private static AudioMixerGroup GroupOf(CueRoute route) => route == CueRoute.Effects ? AudioRoutes.Effects : AudioRoutes.Tells;

        private static void Apply(Voice v, AudioClip clip, in CueMix mix, CueRoute route)
        {
            v.Deferred = false;
            v.Source.Stop();
            if (v.Route != route)
            {
                v.Route = route;
                v.Source.outputAudioMixerGroup = GroupOf(route);
            }
            v.Source.clip = clip;
            v.Source.panStereo = SourcePan(mix.Pan);
            v.Source.volume = Mathf.Clamp01(CueSpatializer.DbToLinear(mix.VolumeDb));
            v.Source.pitch = mix.Pitch;
            v.Filter.enabled = mix.LowpassHz < UNFILTERED_HZ;
            v.Filter.cutoffFrequency = Mathf.Clamp(mix.LowpassHz, 10f, UNFILTERED_HZ);
        }
    }
}
