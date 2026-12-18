using Sightless.Audio;
using Sightless.Core;
using Sightless.Player;
using Sightless.Settings;
using UnityEngine;

namespace Sightless.World
{
    /// <summary>
    /// The hidden teapot (GDD 2.6, 5.4: R7; DEV-14 spec D). It boils: a looped sound panned by where it is and full within
    /// 3 u, silent from 14 u (<see cref="PresenceLoopMath"/>), so it is found by ear. The Disciple's body touching its 1 × 1 u
    /// zone takes it: one more Tea charge for good and one more now (<see cref="TeaUpgrade"/>), a pickup sound, and it is
    /// gone. The loop remembers it by <see cref="Id"/>: it does not come back after waking.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Teapot : MonoBehaviour
    {
        [Tooltip("Stable id, unique in the scene.")]
        [SerializeField] private string id = "teapot";
        [Tooltip("Pickup zone, u: centred on x, standing on this object's y. Spec: 1 × 1.")]
        [SerializeField] private Vector2 zoneSize = new Vector2(1f, 1f);
        [Tooltip("Full loudness within this distance (u).")]
        [SerializeField, Min(0f)] private float fullWithin = 3f;
        [Tooltip("Silent from this distance (u).")]
        [SerializeField, Min(0.1f)] private float silentAt = 14f;
        [SerializeField] private DreamLoop loop;
        [SerializeField] private PlayerHealth health;
        [Tooltip("The player's sensor: its body box.")]
        [SerializeField] private PlayerHazardSensor sensor;
        [OptionalReference]
        [SerializeField] private WorldSoundsConfig sounds;
        [Tooltip("Optional: the pan law and stereo swap of the combat audio (GDD 3.3). Empty = the GDD defaults.")]
        [OptionalReference]
        [SerializeField] private CombatAudioConfig spatial;
        [OptionalReference]
        [SerializeField] private AudioCueScheduler scheduler;
        [Tooltip("The looping boil. Made at run time when empty.")]
        [OptionalReference]
        [SerializeField] private AudioSource boil;

        /// <summary>Stable id.</summary>
        public string Id => id;
        /// <summary>True once taken.</summary>
        public bool IsTaken => loop != null ? loop.State.IsTeapotTaken(id) : _taken;
        /// <summary>The pickup zone in world space.</summary>
        public Rect Zone
        {
            get
            {
                Vector2 p = transform.position;
                return new Rect(p.x - zoneSize.x * 0.5f, p.y, zoneSize.x, zoneSize.y);
            }
        }
        /// <summary>The boil's volume set last, 0..1 (before the clip's own level).</summary>
        public float LastVolume { get; private set; }
        /// <summary>The boil's pan set last.</summary>
        public float LastPan { get; private set; }

        private bool _taken;

        /// <summary>Sets the id (tests, builders).</summary>
        public void Configure(string teapotId) => id = teapotId;

        private void Start()
        {
            if (IsTaken)
            {
                gameObject.SetActive(false);
                return;
            }
            if (boil == null)
            {
                boil = gameObject.AddComponent<AudioSource>();
                boil.playOnAwake = false;
            }
            if (boil.outputAudioMixerGroup == null) boil.outputAudioMixerGroup = AudioRoutes.Effects;
            boil.clip = sounds != null ? sounds.TeapotBoilClip : null;
            boil.loop = true;
            boil.spatialBlend = 0f;
            boil.volume = 0f;
            if (boil.clip != null) boil.Play();
        }

        private void Update()
        {
            if (sensor == null) return;
            Listen(sensor.transform.position);
        }

        private void FixedUpdate()
        {
            if (sensor != null) TryTake(sensor.BodyRect);
        }

        /// <summary>Sets the boil's pan and volume for a listener at <paramref name="listener"/> (Update; tests call it).</summary>
        public void Listen(Vector2 listener)
        {
            Vector2 offset = (Vector2)transform.position - listener;
            SpatialAudioSettings s = spatial != null ? spatial.Spatial : SpatialAudioSettings.GddDefault;
            LastPan = PresenceLoopMath.Pan(offset.x, s, spatial != null && spatial.SwapStereo);
            LastVolume = PresenceLoopMath.Volume(offset.magnitude, fullWithin, silentAt);
            if (boil == null) return;
            boil.panStereo = PanSwap.Apply(LastPan, GameSettings.Shared.SwapChannels);
            boil.volume = LastVolume * CueSpatializer.DbToLinear(sounds != null ? sounds.TeapotBoilVolumeDb : 0f);
        }

        /// <summary>The body box <paramref name="body"/> touched the zone: takes the teapot. True when taken now.</summary>
        public bool TryTake(Rect body)
        {
            if (IsTaken || health == null || !health.IsPlaying || !ZoneOverlap.Overlaps(body, Zone)) return false;
            _taken = true;
            loop?.State.TakeTeapot(id);
            TeaUpgrade.Apply(health.Model);
            if (boil != null) boil.Stop();
            if (scheduler != null && sounds != null)
                scheduler.PlayNow(sounds.TeapotPickupClip, new CueMix(0f, sounds.TeapotPickupVolumeDb));
            Debug.Log($"[Teapot] {id} taken: Tea {health.Model.TeaCharges}/{health.Model.MaxTeaCharges}.", this);
            gameObject.SetActive(false);
            return true;
        }

        private void OnDrawGizmos()
        {
            Rect r = Zone;
            Gizmos.color = new Color(0.9f, 0.75f, 0.3f, 0.9f);
            Gizmos.DrawWireCube(r.center, new Vector3(r.width, r.height, 0f));
            Gizmos.color = new Color(0.9f, 0.75f, 0.3f, 0.25f);
            Gizmos.DrawWireSphere(transform.position, fullWithin);
            Gizmos.DrawWireSphere(transform.position, silentAt);
        }
    }
}
