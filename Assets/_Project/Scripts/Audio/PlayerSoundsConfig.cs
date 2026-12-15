using UnityEngine;

namespace Sightless.Audio
{
    /// <summary>
    /// The Disciple's own health sounds (GDD 2.6, 3.4; DEV-08 spec C): all centred (pan 0), in the "player sounds" group,
    /// small enough never to cover a tell. Placeholders until AUD-05 (tracker A031, A048, A049, A050, A107).
    /// Asset: Assets/_Project/Data/Config/PlayerSoundsConfig.asset.
    /// </summary>
    [CreateAssetMenu(menuName = "Sightless/Audio/Player Sounds Config", fileName = "PlayerSoundsConfig")]
    public sealed class PlayerSoundsConfig : ScriptableObject
    {
        [Tooltip("Tea drunk (tracker A048).")]
        [SerializeField] private AudioClip teaDrinkClip;
        [SerializeField, Range(-40f, 6f)] private float teaDrinkVolumeDb = -8f;
        [Tooltip("The last charge was drunk: empty flask (tracker A049), after the drink.")]
        [SerializeField] private AudioClip flaskEmptyClip;
        [SerializeField, Range(-40f, 6f)] private float flaskEmptyVolumeDb = -8f;
        [Tooltip("The empty-flask sound starts this long after the drink sound (s).")]
        [SerializeField, Range(0f, 1f)] private float flaskEmptyDelaySeconds = 0.3f;
        [Tooltip("A Tea press that does nothing: \"no\" (tracker A107).")]
        [SerializeField] private AudioClip teaDeniedClip;
        [SerializeField, Range(-40f, 6f)] private float teaDeniedVolumeDb = -10f;
        [Tooltip("Death (tracker A050).")]
        [SerializeField] private AudioClip deathClip;
        [SerializeField, Range(-40f, 6f)] private float deathVolumeDb = -4f;
        [Tooltip("Waking at the Ash Shrine after the dream loop (DEV-14): a short deep bell, on the black screen.")]
        [SerializeField] private AudioClip dreamWakeClip;
        [SerializeField, Range(-40f, 6f)] private float dreamWakeVolumeDb = -6f;
        [Tooltip("Touching spikes (DEV-14 Q5): a sharp stab, clearly unlike the pit.")]
        [SerializeField] private AudioClip spikesHitClip;
        [SerializeField, Range(-40f, 6f)] private float spikesHitVolumeDb = -6f;
        [Tooltip("Falling into a pit (DEV-14 Q5): a short falling wind.")]
        [SerializeField] private AudioClip pitFallClip;
        [SerializeField, Range(-40f, 6f)] private float pitFallVolumeDb = -6f;
        [Tooltip("Low-health heartbeat (tracker A031): low and quiet, never in the 1-8 kHz band of the tells (GDD 3.4).")]
        [SerializeField] private AudioClip heartbeatClip;
        [SerializeField, Range(-40f, 6f)] private float heartbeatVolumeDb = -14f;
        [Tooltip("Seconds between heartbeats. Spec: ~0.8.")]
        [SerializeField, Range(0.3f, 2f)] private float heartbeatIntervalSeconds = 0.8f;
        [Tooltip("Beats are scheduled this far ahead on the dsp clock, for an even pulse (s).")]
        [SerializeField, Range(0.02f, 0.5f)] private float heartbeatLookaheadSeconds = 0.1f;

        /// <summary>Tea drink clip.</summary>
        public AudioClip TeaDrinkClip => teaDrinkClip;
        /// <summary>Tea drink volume (dB).</summary>
        public float TeaDrinkVolumeDb => teaDrinkVolumeDb;
        /// <summary>Empty-flask clip.</summary>
        public AudioClip FlaskEmptyClip => flaskEmptyClip;
        /// <summary>Empty-flask volume (dB).</summary>
        public float FlaskEmptyVolumeDb => flaskEmptyVolumeDb;
        /// <summary>Delay of the empty-flask sound after the drink (s).</summary>
        public float FlaskEmptyDelaySeconds => flaskEmptyDelaySeconds;
        /// <summary>"No" clip.</summary>
        public AudioClip TeaDeniedClip => teaDeniedClip;
        /// <summary>"No" volume (dB).</summary>
        public float TeaDeniedVolumeDb => teaDeniedVolumeDb;
        /// <summary>Death clip.</summary>
        public AudioClip DeathClip => deathClip;
        /// <summary>Death volume (dB).</summary>
        public float DeathVolumeDb => deathVolumeDb;
        /// <summary>Dream wake clip (DEV-14).</summary>
        public AudioClip DreamWakeClip => dreamWakeClip;
        /// <summary>Dream wake volume (dB).</summary>
        public float DreamWakeVolumeDb => dreamWakeVolumeDb;
        /// <summary>Spikes clip (DEV-14).</summary>
        public AudioClip SpikesHitClip => spikesHitClip;
        /// <summary>Spikes volume (dB).</summary>
        public float SpikesHitVolumeDb => spikesHitVolumeDb;
        /// <summary>Pit clip (DEV-14).</summary>
        public AudioClip PitFallClip => pitFallClip;
        /// <summary>Pit volume (dB).</summary>
        public float PitFallVolumeDb => pitFallVolumeDb;
        /// <summary>Heartbeat clip.</summary>
        public AudioClip HeartbeatClip => heartbeatClip;
        /// <summary>Heartbeat volume (dB).</summary>
        public float HeartbeatVolumeDb => heartbeatVolumeDb;
        /// <summary>Seconds between beats.</summary>
        public float HeartbeatIntervalSeconds => heartbeatIntervalSeconds;
        /// <summary>Scheduling lookahead of the beats (s).</summary>
        public float HeartbeatLookaheadSeconds => heartbeatLookaheadSeconds;
    }
}
