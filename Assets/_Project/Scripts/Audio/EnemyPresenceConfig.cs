using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sightless.Audio
{
    /// <summary>
    /// Tuning and clips of the enemy presence sounds (AUD-04, GDD 3.3): footsteps on stone and on wood (one-way platforms),
    /// breaths and armor rustles while standing. Asset: Assets/_Project/Data/Config/EnemyPresenceConfig.asset.
    /// </summary>
    [CreateAssetMenu(menuName = "Sightless/Audio/Enemy Presence Config", fileName = "EnemyPresenceConfig")]
    public sealed class EnemyPresenceConfig : ScriptableObject
    {
        [Header("Clips (tracker A2xx)")]
        [SerializeField] private AudioClip[] stoneSteps = Array.Empty<AudioClip>();
        [SerializeField] private AudioClip[] woodSteps = Array.Empty<AudioClip>();
        [SerializeField] private AudioClip[] breaths = Array.Empty<AudioClip>();
        [SerializeField] private AudioClip[] armors = Array.Empty<AudioClip>();

        [Header("Level (dB, before the GDD 3.3 distance law)")]
        [SerializeField, Range(-40f, 6f)] private float stepVolumeDb = -10f;
        [SerializeField, Range(-40f, 6f)] private float breathVolumeDb = -12f;
        [SerializeField, Range(-40f, 6f)] private float armorVolumeDb = -12f;

        [Header("Walking")]
        [Tooltip("One footstep per this much distance walked (u). 0.9: patrol 1.5 u/s ≈ 0.6 s, chase 3.5 u/s ≈ 0.26 s.")]
        [SerializeField, Min(0.1f)] private float stepDistance = 0.9f;
        [Tooltip("The body counts as still this long after its last step (s).")]
        [SerializeField, Min(0f)] private float walkHoldSeconds = 0.15f;
        [Tooltip("A step shorter than this (u) is not walking (float noise, a push).")]
        [SerializeField, Min(0f)] private float walkMinStep = 0.01f;
        [Tooltip("A step longer than this (u) is a teleport (reset, respawn), not walking.")]
        [SerializeField, Min(0.1f)] private float walkMaxStep = 1f;

        [Header("Standing")]
        [SerializeField, Min(0.1f)] private float idleMinSeconds = 1.5f;
        [SerializeField, Min(0.1f)] private float idleMaxSeconds = 3f;

        [Header("Distance")]
        [Tooltip("Not heard beyond this distance from the player (u).")]
        [SerializeField, Min(1f)] private float audibleDistance = 14f;
        [Tooltip("The fade-out to audibleDistance starts here (u).")]
        [SerializeField, Min(0f)] private float fadeStartDistance = 12f;
        [Tooltip("Pitch is varied by up to this fraction either way.")]
        [SerializeField, Range(0f, 0.2f)] private float pitchVariation = 0.04f;

        [Header("Silence")]
        [Tooltip("The enemy stays silent this long after the T of its last planned hit (s): its recovery (AI AttackRecoverySeconds).")]
        [SerializeField, Min(0f)] private float silentTailSeconds = 0.5f;

        /// <summary>Stone footsteps (4).</summary>
        public IReadOnlyList<AudioClip> StoneSteps => stoneSteps;
        /// <summary>Wood footsteps (4).</summary>
        public IReadOnlyList<AudioClip> WoodSteps => woodSteps;
        /// <summary>Breaths (2).</summary>
        public IReadOnlyList<AudioClip> Breaths => breaths;
        /// <summary>Armor rustles (2).</summary>
        public IReadOnlyList<AudioClip> Armors => armors;
        /// <summary>Footstep level (dB).</summary>
        public float StepVolumeDb => stepVolumeDb;
        /// <summary>Breath level (dB).</summary>
        public float BreathVolumeDb => breathVolumeDb;
        /// <summary>Armor level (dB).</summary>
        public float ArmorVolumeDb => armorVolumeDb;
        /// <summary>Smallest step that counts as walking (u).</summary>
        public float WalkMinStep => walkMinStep;
        /// <summary>Largest step that counts as walking (u).</summary>
        public float WalkMaxStep => walkMaxStep;
        /// <summary>Silence after the last planned hit (s).</summary>
        public float SilentTailSeconds => silentTailSeconds;

        /// <summary>The model settings these values make.</summary>
        public EnemyPresenceSettings ToSettings() => new EnemyPresenceSettings
        {
            StepDistance = stepDistance, IdleMinSeconds = idleMinSeconds, IdleMaxSeconds = idleMaxSeconds,
            AudibleDistance = audibleDistance, FadeStartDistance = Mathf.Min(fadeStartDistance, audibleDistance),
            PitchVariation = pitchVariation, WalkHoldSeconds = walkHoldSeconds, StoneVariants = stoneSteps.Length,
            WoodVariants = woodSteps.Length, BreathVariants = breaths.Length, ArmorVariants = armors.Length,
        };

        /// <summary>Level of a <paramref name="kind"/> (dB).</summary>
        public float VolumeDbOf(PresenceKind kind) =>
            kind == PresenceKind.Step ? stepVolumeDb : kind == PresenceKind.Breath ? breathVolumeDb : armorVolumeDb;

        /// <summary>The clip of <paramref name="cue"/>, or null when its list is empty or too short.</summary>
        public AudioClip ClipOf(in PresenceCue cue)
        {
            IReadOnlyList<AudioClip> list = cue.Kind == PresenceKind.Step
                ? (cue.Surface == PresenceSurface.Wood ? woodSteps : stoneSteps)
                : cue.Kind == PresenceKind.Breath ? breaths : armors;
            return cue.Variant >= 0 && cue.Variant < list.Count ? list[cue.Variant] : null;
        }
    }
}
