using Sightless.Core;
using Sightless.Core.Timing;
using Sightless.Player;
using Sightless.Settings;
using UnityEngine;

namespace Sightless.Audio
{
    /// <summary>Scene-owned Disciple footsteps and optional courtyard ambience.</summary>
    [RequireComponent(typeof(AudioCueScheduler))]
    public sealed class DiscipleSceneAudio : MonoBehaviour
    {
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private AudioClip[] stoneSteps;
        [SerializeField] private AudioClip[] woodSteps;
        [SerializeField, Min(0.1f)] private float stride = 2.2f;
        [SerializeField] private float stepDb = -14f;
        [SerializeField, OptionalReference] private AudioClip ambience;
        [SerializeField] private float ambienceDb = -2f;
        [SerializeField, Min(0f)] private float duckDb = 6f;

        private readonly SurfaceProbe _surface = new SurfaceProbe();
        private AudioCueScheduler _scheduler;
        private AudioSource _loop;
        private float _distance;
        private int _stoneIndex;
        private int _woodIndex;

        private void Awake()
        {
            _scheduler = GetComponent<AudioCueScheduler>();
            if (ambience == null) return;
            _loop = gameObject.AddComponent<AudioSource>();
            _loop.playOnAwake = false;
            _loop.loop = true;
            _loop.clip = ambience;
            _loop.spatialBlend = 0f;
            _loop.volume = CueSpatializer.DbToLinear(ambienceDb);
        }

        private void OnEnable()
        {
            if (motor != null) motor.LocomotionSample += OnLocomotion;
        }

        private void Start()
        {
            if (_loop != null) _loop.outputAudioMixerGroup = AudioRoutes.Ambience;
        }

        private void OnDisable()
        {
            if (motor != null) motor.LocomotionSample -= OnLocomotion;
            if (_loop != null) _loop.Stop();
            _distance = 0f;
        }

        private void LateUpdate()
        {
            if (_loop == null) return;
            _loop.volume = CueSpatializer.DbToLinear(ambienceDb - (_scheduler.IsAttackTellSounding ? duckDb : 0f));
            if (!GamePause.IsPaused && !AudioListener.pause && !_loop.mute && !_loop.isPlaying) _loop.Play();
        }

        private void OnLocomotion(float horizontalDistance, Vector2 feet, bool eligible)
        {
            if (!AdvanceStride(ref _distance, horizontalDistance, eligible, stride)) return;
            bool wood = _surface.At(feet) == PresenceSurface.Wood;
            AudioClip[] clips = wood ? woodSteps : stoneSteps;
            if (clips == null || clips.Length == 0) return;
            ref int index = ref (wood ? ref _woodIndex : ref _stoneIndex);
            _scheduler.PlayNow(clips[index], new CueMix(0f, stepDb));
            index = (index + 1) % clips.Length;
        }

        /// <summary>Accumulates travelled ground distance and clears it when locomotion is interrupted.</summary>
        public static bool AdvanceStride(ref float distance, float travel, bool eligible, float stride)
        {
            if (!eligible)
            {
                distance = 0f;
                return false;
            }
            stride = Mathf.Max(0.1f, stride);
            distance += Mathf.Abs(travel);
            if (distance < stride) return false;
            distance %= stride;
            return true;
        }
    }
}
