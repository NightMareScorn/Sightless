using UnityEngine;

namespace Sightless.Audio
{
    /// <summary>
    /// Sounds of the things in an area (DEV-14; GDD 2.6, 5.3, 5.4): Shrines, shortcut doors, the teapot. Placeholders until
    /// the AUD tasks (tracker rows A094, A120–A123). Asset: Assets/_Project/Data/Config/WorldSoundsConfig.asset.
    /// </summary>
    [CreateAssetMenu(menuName = "Sightless/Audio/World Sounds Config", fileName = "WorldSoundsConfig")]
    public sealed class WorldSoundsConfig : ScriptableObject
    {
        [Header("Shrine (GDD 5.3)")]
        [Tooltip("Passing a Shrine for the first time in a loop: a small bell.")]
        [SerializeField] private AudioClip shrineTouchClip;
        [SerializeField, Range(-40f, 6f)] private float shrineTouchVolumeDb = -8f;
        [Tooltip("E at a rest Shrine: full health and Tea (the Tea drink sound for now).")]
        [SerializeField] private AudioClip shrineRefillClip;
        [SerializeField, Range(-40f, 6f)] private float shrineRefillVolumeDb = -8f;

        [Header("Shortcut door (GDD 5.4)")]
        [Tooltip("Opened from its open side, for good.")]
        [SerializeField] private AudioClip doorOpenClip;
        [SerializeField, Range(-40f, 6f)] private float doorOpenVolumeDb = -6f;
        [Tooltip("Pushed from the locked side: a rattle, so the ear knows it is a door.")]
        [SerializeField] private AudioClip doorLockedClip;
        [SerializeField, Range(-40f, 6f)] private float doorLockedVolumeDb = -8f;

        [Header("Teapot (GDD 2.6, 5.4)")]
        [Tooltip("Boiling, looped, panned and fading with distance (tracker A094).")]
        [SerializeField] private AudioClip teapotBoilClip;
        [SerializeField, Range(-40f, 6f)] private float teapotBoilVolumeDb = -10f;
        [Tooltip("Taken: Tea +1.")]
        [SerializeField] private AudioClip teapotPickupClip;
        [SerializeField, Range(-40f, 6f)] private float teapotPickupVolumeDb = -6f;

        /// <summary>Shrine touch clip.</summary>
        public AudioClip ShrineTouchClip => shrineTouchClip;
        /// <summary>Shrine touch volume (dB).</summary>
        public float ShrineTouchVolumeDb => shrineTouchVolumeDb;
        /// <summary>Rest Shrine refill clip.</summary>
        public AudioClip ShrineRefillClip => shrineRefillClip;
        /// <summary>Rest Shrine refill volume (dB).</summary>
        public float ShrineRefillVolumeDb => shrineRefillVolumeDb;
        /// <summary>Door open clip.</summary>
        public AudioClip DoorOpenClip => doorOpenClip;
        /// <summary>Door open volume (dB).</summary>
        public float DoorOpenVolumeDb => doorOpenVolumeDb;
        /// <summary>Door locked clip.</summary>
        public AudioClip DoorLockedClip => doorLockedClip;
        /// <summary>Door locked volume (dB).</summary>
        public float DoorLockedVolumeDb => doorLockedVolumeDb;
        /// <summary>Teapot boil clip (looped).</summary>
        public AudioClip TeapotBoilClip => teapotBoilClip;
        /// <summary>Teapot boil volume at full (dB).</summary>
        public float TeapotBoilVolumeDb => teapotBoilVolumeDb;
        /// <summary>Teapot pickup clip.</summary>
        public AudioClip TeapotPickupClip => teapotPickupClip;
        /// <summary>Teapot pickup volume (dB).</summary>
        public float TeapotPickupVolumeDb => teapotPickupVolumeDb;
    }
}
