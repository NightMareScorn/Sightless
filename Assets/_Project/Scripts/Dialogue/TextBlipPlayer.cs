using System.Collections.Generic;
using Sightless.Audio;
using Sightless.Core;
using UnityEngine;
using UnityEngine.Audio;

namespace Sightless.Dialogue
{
    /// <summary>
    /// Plays text blips (GDD 3.6, 3.4; DEV-06 spec B, plan decision 2) on its own small pool of 2D voices, not through the
    /// <see cref="AudioCueScheduler"/>: 20 blips a second must never steal a voice from an enemy tell (priority 4, never
    /// over a tell), and the pool can later get its own "Text sounds" mixer group. Pan 0. Variant a / b never twice in a
    /// row (<see cref="VariantPicker"/>); pitch = the speaker's base × (1 ± 5 %); volume = "Text sounds" × the speaker's.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TextBlipPlayer : MonoBehaviour
    {
        [SerializeField] private DialogueConfig config;
        [Tooltip("Voices in the pool. A blip is 65 ms and at most 20 play a second, so 3 is plenty; the oldest is reused.")]
        [SerializeField, Range(1, 8)] private int voices = 3;
        [Tooltip("Unity voice priority (0 highest, 256 lowest). Tells use the default 128; blips stay below them.")]
        [SerializeField, Range(0, 256)] private int priority = 200;
        [Tooltip("Optional mixer group (\"Text sounds\" later).")]
        [OptionalReference]
        [SerializeField] private AudioMixerGroup output;

        private readonly List<AudioSource> _pool = new List<AudioSource>();
        private readonly Dictionary<DialogueSpeaker, int> _lastVariant = new Dictionary<DialogueSpeaker, int>();
        private System.Random _rng = new System.Random();
        private int _next;

        /// <summary>Blips played since start (readout, tests).</summary>
        public int PlayedCount { get; private set; }
        /// <summary>Pitch of the last blip.</summary>
        public float LastPitch { get; private set; }
        /// <summary>Volume of the last blip.</summary>
        public float LastVolume { get; private set; }
        /// <summary>Clip of the last blip.</summary>
        public AudioClip LastClip { get; private set; }

        /// <summary>
        /// Run-time "Text sounds" level that replaces the config's (sandbox F10); null uses the config. Never written to the
        /// asset.
        /// </summary>
        public float? TextSoundsOverride { get; set; }

        /// <summary>The "Text sounds" volume in use: the override, else the config's, else 1.</summary>
        public float TextSoundsVolume => TextSoundsOverride ?? (config != null ? config.TextSoundsVolume : 1f);

        /// <summary>Replaces the random source (tests).</summary>
        public void SetSeed(int seed) => _rng = new System.Random(seed);

        private void Awake() => EnsurePool();

        private void EnsurePool()
        {
            while (_pool.Count < voices)
            {
                var go = new GameObject($"Blip Voice {_pool.Count}");
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                s.panStereo = 0f;
                s.priority = priority;
                s.outputAudioMixerGroup = output;
                _pool.Add(s);
            }
        }

        /// <summary>
        /// One blip in <paramref name="speaker"/>'s voice. Returns false (silent) for a speaker without blips (System) or
        /// none at all.
        /// </summary>
        public bool Play(DialogueSpeaker speaker)
        {
            if (speaker == null || !speaker.HasBlips) return false;
            EnsurePool();
            _lastVariant.TryGetValue(speaker, out int last);
            if (!_lastVariant.ContainsKey(speaker)) last = -1;
            AudioClip clip = VariantPicker.Pick(speaker.BlipClips, ref last, (float)_rng.NextDouble());
            _lastVariant[speaker] = last;
            if (clip == null) return false;

            float variation = config != null ? config.Settings.blipPitchVariation : DialogueSettings.Default.blipPitchVariation;
            float textSounds = TextSoundsVolume;
            LastPitch = BlipRule.Pitch(speaker.BasePitch, variation, (float)_rng.NextDouble());
            LastVolume = textSounds * speaker.Volume;
            LastClip = clip;
            PlayedCount++;

            AudioSource s = PickVoice();
            s.Stop();
            s.clip = clip;
            s.pitch = LastPitch;
            s.volume = LastVolume;
            s.priority = priority;
            if (Application.isPlaying) s.Play();
            return true;
        }

        /// <summary>Stops every blip.</summary>
        public void StopAll()
        {
            foreach (AudioSource s in _pool)
                if (s != null) s.Stop();
        }

        private AudioSource PickVoice()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                AudioSource s = _pool[(_next + i) % _pool.Count];
                if (s.isPlaying) continue;
                _next = (_next + i + 1) % _pool.Count;
                return s;
            }
            AudioSource oldest = _pool[_next];
            _next = (_next + 1) % _pool.Count;
            return oldest;
        }
    }
}
