using Sightless.Settings;
using System;
using System.Collections.Generic;
using Sightless.Player;
using UnityEngine;

namespace Sightless.CameraRig
{
    /// <summary>
    /// The gameplay camera (GDD 2.10, GD-07): moves the transform it is on (a passive Cinemachine
    /// camera, or a Camera) every LateUpdate. Follows the Disciple with <see cref="FollowCameraModel"/>
    /// (Dead Cells-style spring; no vertical dead zone while standing), stays inside the current
    /// <see cref="CameraRoom"/>, cuts on a teleport and on a room change (or slides to the next room over
    /// <c>roomBlendSeconds</c>, LD-02), lowers the target while falling (<see cref="FallLookDown"/>) and adds
    /// shake and bump (<see cref="CameraShakeModel"/>). The final position is snapped to whole
    /// pixels. All tuning lives in <see cref="CameraConfig"/> and is re-read every frame, so the
    /// asset can be tuned in Play mode.
    /// </summary>
    /// <example>
    /// <code>
    /// gameCamera.Shake(ShakeKind.Hit);          // at or after the hit, never before (GDD 2.10)
    /// gameCamera.Bump(new Vector2(0f, -2f));    // 2 px dip
    /// </code>
    /// </example>
    [DisallowMultipleComponent]
    public sealed class GameCamera : MonoBehaviour
    {
        private const float PIXELS_PER_UNIT = 32f;

        [SerializeField] private CameraConfig config;
        [Tooltip("The Disciple: its transform is the feet position.")]
        [SerializeField] private PlayerMotor player;
        [Tooltip("Rooms in this scene. The camera stays inside the one that contains the Disciple.")]
        [SerializeField] private CameraRoom[] rooms = Array.Empty<CameraRoom>();
        [Tooltip("Seconds to slide to the next room when the Disciple walks or falls into it. 0 = cut. A teleport, a respawn "
            + "and a wake always cut.")]
        [SerializeField, Min(0f)] private float roomBlendSeconds;
        [Tooltip("Settings \"Screen shake\": 0, 0.5 or 1.")]
        [SerializeField, Range(0f, 1f)] private float shakeIntensity = 1f;

        private readonly List<Rect> _roomRects = new List<Rect>();
        private readonly CameraShakeModel _shake = new CameraShakeModel();
        private readonly FallLookDown _lookDown = new FallLookDown();
        private readonly CameraHoldBlend _hold = new CameraHoldBlend();
        private readonly CameraRoomSlide _slide = new CameraRoomSlide();
        private Vector2 _shown;
        private Vector2 _holdFocus;
        private FollowCameraModel _follow;
        private int _room = -1;
        private Vector2 _lastFeet;
        private bool _started;
        private float _depth;

        /// <summary>Index of the room the camera is in, or -1.</summary>
        public int CurrentRoom => _room;

        /// <summary>Followed point minus camera focus, u: how far the camera trails (diagnostics).</summary>
        public Vector2 Lag { get; private set; }

        /// <summary>Current look-down offset of the target, u (≤ 0; diagnostics).</summary>
        public float LookDown { get; private set; }

        /// <summary>This frame's shake + bump offset, whole pixels (diagnostics).</summary>
        public Vector2Int ShakePixels { get; private set; }

        /// <summary>Settings "Screen shake" (0..1).</summary>
        public float ShakeIntensity
        {
            get => shakeIntensity;
            set => shakeIntensity = Mathf.Clamp01(value);
        }

        /// <summary>The last shake started (diagnostics, tests), or null before any.</summary>
        public ShakeKind? LastShake { get; private set; }
        /// <summary>Number of shakes started (diagnostics, tests).</summary>
        public int ShakeCount { get; private set; }
        /// <summary>True while a shake runs.</summary>
        public bool IsShaking => _shake.IsShaking;

        /// <summary>Starts the shake for <paramref name="kind"/>, replacing any running shake.</summary>
        public void Shake(ShakeKind kind)
        {
            if (config == null) return;
            _shake.Shake(config.Shake(kind));
            LastShake = kind;
            ShakeCount++;
        }

        /// <summary>Abruptly offsets the camera by <paramref name="pixels"/> (x right, y up); it then eases back.</summary>
        public void Bump(Vector2 pixels) => _shake.Bump(pixels);

        /// <summary>Cuts to the Disciple on the next frame (respawn, scripted move). A hold in progress jumps to its end.</summary>
        public void CutToPlayer() => _started = false;

        /// <summary>True while the camera is held (or easing toward) a fixed point (<see cref="SetHold"/>).</summary>
        public bool IsHeld => _hold.IsHeld;
        /// <summary>Weight of the held point this frame, 0..1 (diagnostics, tests).</summary>
        public float HoldWeight => _hold.Weight;

        /// <summary>
        /// Holds the camera centre at <paramref name="focus"/> (u), or releases it with null (LD-01 spec D: an arena locks the
        /// camera at its centre). The change eases over <paramref name="blendSeconds"/> with a smoothstep (no cut); the follow
        /// camera keeps tracking underneath, so the release eases back to where it would be. Shake still applies.
        /// </summary>
        public void SetHold(Vector2? focus, float blendSeconds = 0.35f)
        {
            _hold.BlendSeconds = blendSeconds;
            if (focus.HasValue)
            {
                _holdFocus = focus.Value;
                _hold.Hold();
            }
            else _hold.Release();
        }

        private void Awake()
        {
            _follow = new FollowCameraModel(FollowCameraSettings.Reference);
            _depth = transform.position.z;
        }

        private void OnEnable()
        {
            _started = false;
            _room = -1;
            _roomRects.Clear();
            foreach (CameraRoom r in rooms)
                _roomRects.Add(r != null ? r.Bounds : default);
            if (player != null) player.HardLanded += OnHardLanded;
        }

        private void OnDisable()
        {
            if (player != null) player.HardLanded -= OnHardLanded;
            _shake.Stop();
        }

        private void LateUpdate()
        {
            if (config == null || player == null) return;

            FollowCameraSettings settings = config.FollowSettings;
            // Standing: no vertical slack, so the camera settles exactly on the ground stood on.
            if (player.IsGrounded) settings.DeadZonePctY = config.DeadZonePctYGrounded;
            _follow.Settings = settings;
            Vector2 feet = player.transform.position;

            int room = CameraRoomSelector.Select(_roomRects, _room, feet);
            bool jump = !_started || (feet - _lastFeet).sqrMagnitude > config.CutDistance * config.CutDistance;
            bool slide = !jump && room != _room && roomBlendSeconds > 0f;
            bool cut = jump || room != _room;
            _room = room;
            _lastFeet = feet;
            Rect? bounds = _room >= 0 ? _roomRects[_room] : (Rect?)null;

            if (cut) _lookDown.Reset(feet.y);
            LookDown = _lookDown.Step(feet.y, player.IsGrounded, player.Velocity.y,
                config.LookDownMax, config.LookDownTrigger);
            float roomOffset = _room >= 0 && rooms[_room] != null ? rooms[_room].TargetOffsetAt(feet.y) : 0f;
            Vector2 target = feet + config.TargetOffset + new Vector2(0f, LookDown + roomOffset);

            if (cut)
            {
                _follow.SnapTo(target, bounds); // no glide across the dark
                if (slide) _slide.Begin(_shown - _follow.Focus, roomBlendSeconds);
                else
                {
                    _slide.Cancel();
                    _hold.Snap();
                }
                _started = true;
            }
            Vector2 focus = _follow.Step(target, feet, bounds, Time.deltaTime);
            Lag = target - focus;
            focus += _slide.Step(Time.deltaTime);
            _shown = focus;
            float holdWeight = _hold.Step(Time.deltaTime);
            if (holdWeight > 0f) focus = Vector2.LerpUnclamped(focus, _holdFocus, holdWeight);

            _shake.MaxPixels = config.ShakeMaxPixels;
            _shake.BumpFriction = config.BumpFriction;
            _shake.Intensity = shakeIntensity;
            Vector2Int shake = _shake.Step(Time.deltaTime);
            int shakePercent = GameSettings.Shared.ShakePercent; // Settings: 0 / 50 / 100 %, whole pixels rounded down
            ShakePixels = new Vector2Int(ShakeScale.Pixels(shake.x, shakePercent), ShakeScale.Pixels(shake.y, shakePercent));

            transform.position = new Vector3(
                Mathf.Round(focus.x * PIXELS_PER_UNIT + ShakePixels.x) / PIXELS_PER_UNIT,
                Mathf.Round(focus.y * PIXELS_PER_UNIT + ShakePixels.y) / PIXELS_PER_UNIT,
                _depth);
        }

        private void OnHardLanded() => Shake(ShakeKind.HardLanding);
    }
}
