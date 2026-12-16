using Sightless.Audio;
using Sightless.Core;
using Sightless.Input;
using Sightless.Player;
using UnityEngine;

namespace Sightless.World
{
    /// <summary>
    /// A shortcut door (GDD 5.4; DEV-14 spec C): a 1 × 3 u block standing on this object's position, solid from both sides
    /// while closed. Opens for good when the Disciple's feet come against it from its open side (no key); rattles when
    /// pushed from the other side. The loop remembers it by <see cref="Id"/> (<see cref="DreamLoopState.OpenDoor"/>), so it
    /// stays open after waking. Rules in <see cref="ShortcutDoorModel"/>.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    [DisallowMultipleComponent]
    public sealed class ShortcutDoor : MonoBehaviour
    {
        [Tooltip("Stable id, unique in the scene (the loop remembers open doors by it).")]
        [SerializeField] private string id = "door";
        [Tooltip("The side it opens from (Area 1: Right, from R11).")]
        [SerializeField] private DoorSide openSide = DoorSide.Right;
        [Tooltip("Door size, u: centred on x, standing on this object's y. GDD: 1 × 3.")]
        [SerializeField] private Vector2 size = new Vector2(1f, 3f);
        [SerializeField] private DreamLoop loop;
        [Tooltip("The player's sensor: its body box.")]
        [SerializeField] private PlayerHazardSensor sensor;
        [SerializeField] private InputReader input;
        [OptionalReference]
        [SerializeField] private WorldSoundsConfig sounds;
        [OptionalReference]
        [SerializeField] private AudioCueScheduler scheduler;

        [Header("Look")]
        [OptionalReference]
        [SerializeField] private SpriteRenderer body;
        [OptionalReference]
        [SerializeField] private Sprite closedSprite;
        [Tooltip("Empty: nothing is drawn while open.")]
        [OptionalReference]
        [SerializeField] private Sprite openSprite;

        private ShortcutDoorModel _model;
        private BoxCollider2D _collider;

        /// <summary>Stable id.</summary>
        public string Id => id;
        /// <summary>The side it opens from.</summary>
        public DoorSide OpenSide => openSide;
        /// <summary>True once opened.</summary>
        public bool IsOpen => Model.IsOpen;
        /// <summary>The rules (made on first use).</summary>
        public ShortcutDoorModel Model => _model ??= new ShortcutDoorModel(openSide);
        /// <summary>The door in world space.</summary>
        public Rect Bounds
        {
            get
            {
                Vector2 p = transform.position;
                return new Rect(p.x - size.x * 0.5f, p.y, size.x, size.y);
            }
        }

        /// <summary>Sets the data (tests, builders).</summary>
        public void Configure(string doorId, DoorSide side)
        {
            id = doorId;
            openSide = side;
            _model = null;
            FitCollider();
        }

        private void Awake() => FitCollider();

        private void Start()
        {
            if (loop != null && loop.State.IsDoorOpen(id)) Open(playSound: false);
            else Apply();
        }

        private void FitCollider()
        {
            _collider = GetComponent<BoxCollider2D>();
            _collider.size = size;
            _collider.offset = new Vector2(0f, size.y * 0.5f);
        }

        private void FixedUpdate()
        {
            if (sensor == null || IsOpen) return;
            Rect bodyRect = sensor.BodyRect;
            Touch(bodyRect, sensor.transform.position.y, input != null ? input.Move.x : 0f, Time.timeAsDouble);
        }

        /// <summary>One step of the player's body against the door (FixedUpdate; tests call it directly).</summary>
        public DoorContact Touch(Rect bodyRect, float feetY, float moveX, double now)
        {
            DoorContact c = Model.Step(Bounds, bodyRect, feetY, moveX, now);
            if (c == DoorContact.Open)
            {
                loop?.State.OpenDoor(id);
                Open(playSound: true);
            }
            else if (c == DoorContact.LockedRattle)
            {
                Play(sounds != null ? sounds.DoorLockedClip : null, sounds != null ? sounds.DoorLockedVolumeDb : 0f);
                Debug.Log($"[ShortcutDoor] {id}: locked from this side.", this);
            }
            return c;
        }

        private void Open(bool playSound)
        {
            Model.ForceOpen();
            Apply();
            if (playSound)
            {
                Play(sounds != null ? sounds.DoorOpenClip : null, sounds != null ? sounds.DoorOpenVolumeDb : 0f);
                Debug.Log($"[ShortcutDoor] {id}: opened for good.", this);
            }
        }

        private void Apply()
        {
            if (_collider == null) _collider = GetComponent<BoxCollider2D>();
            _collider.enabled = !IsOpen;
            if (body == null) return;
            Sprite s = IsOpen ? openSprite : closedSprite;
            body.enabled = !IsOpen || openSprite != null;
            if (s != null) body.sprite = s;
        }

        private void Play(AudioClip clip, float db)
        {
            if (scheduler != null && clip != null) scheduler.PlayNow(clip, new CueMix(0f, db));
        }

        private void OnDrawGizmos()
        {
            Rect r = Bounds;
            Gizmos.color = new Color(0.6f, 0.4f, 0.2f, 0.9f);
            Gizmos.DrawWireCube(r.center, new Vector3(r.width, r.height, 0f));
            float x = openSide == DoorSide.Right ? r.xMax + 0.3f : r.xMin - 0.3f;
            Gizmos.DrawLine(new Vector3(x, r.yMin + 1f), new Vector3(x, r.yMin + 2f));
        }
    }
}
