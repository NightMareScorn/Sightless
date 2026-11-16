using System;
using UnityEngine;

namespace Sightless.CameraRig
{
    /// <summary>One screen-shake preset (GDD 2.10): amplitude in whole pixels, linear decay.</summary>
    [Serializable]
    public struct ShakePreset
    {
        /// <summary>Peak offset, whole pixels at 32 PPU.</summary>
        [Min(0)] public int AmplitudePixels;

        /// <summary>Time to decay to zero, s.</summary>
        [Min(0f)] public float DurationSeconds;

        /// <summary>Shake only along y (hard landing).</summary>
        public bool VerticalOnly;

        /// <summary>Creates a preset.</summary>
        public ShakePreset(int amplitudePixels, float durationSeconds, bool verticalOnly = false)
        {
            AmplitudePixels = amplitudePixels;
            DurationSeconds = durationSeconds;
            VerticalOnly = verticalOnly;
        }
    }

    /// <summary>The events that shake the world layer (GDD 2.10). Everything else never shakes.</summary>
    public enum ShakeKind
    {
        /// <summary>Normal hit taken (−20).</summary>
        Hit,
        /// <summary>Heavy boss hit (−40) or a blocked critical hit.</summary>
        HeavyHit,
        /// <summary>Counter landed.</summary>
        Counter,
        /// <summary>Landing after a fall of more than 8 u (vertical only).</summary>
        HardLanding,
        /// <summary>Boss phase change, roof or floor collapse.</summary>
        BossPhase,
    }

    /// <summary>
    /// Camera tuning (GDD 2.10, GD-07). The follow values default to the reference camera of
    /// Dead Cells' lead developer (see <see cref="FollowCameraModel"/>). Distances in units (u).
    /// Asset: Assets/_Project/Data/Config/CameraConfig.asset.
    /// </summary>
    [CreateAssetMenu(menuName = "Sightless/Camera Config", fileName = "CameraConfig")]
    public sealed class CameraConfig : ScriptableObject
    {
        [Header("View")]
        [Tooltip("Visible width, u. 640 px / 32 PPU = 20.")]
        [SerializeField, Min(1f)] private float viewWidth = 20f;
        [Tooltip("Visible height, u. 360 px / 32 PPU = 11.25.")]
        [SerializeField, Min(1f)] private float viewHeight = 11.25f;

        [Header("Target")]
        [Tooltip("The camera follows the Disciple's feet plus this offset, u. (0, 1) puts the feet 1 u below the screen centre.")]
        [SerializeField] private Vector2 targetOffset = new Vector2(0f, 1f);

        [Header("Follow (Dead Cells-style spring)")]
        [Tooltip("Horizontal dead zone, fraction of the view width on each side. The camera rests while the target is within 1.25× this.")]
        [SerializeField, Range(0f, 0.5f)] private float deadZonePctX = 0.04f;
        [Tooltip("Vertical dead zone while in the air, fraction of the view height on each side.")]
        [SerializeField, Range(0f, 0.5f)] private float deadZonePctY = 0.10f;
        [Tooltip("Vertical dead zone while standing. 0 = the camera always re-centres on the ground stood on, " +
                 "so the view below a ledge is never cut short by camera lag (user decision 17/11; not in the reference).")]
        [SerializeField, Range(0f, 0.5f)] private float deadZonePctYGrounded = 0f;
        [Tooltip("Overall follow speed. 1 = reference. Higher = tighter camera, less lag.")]
        [SerializeField, Range(0.01f, 10f)] private float trackingSpeed = 1f;
        [Tooltip("Horizontal pull per frame per unit beyond the dead zone.")]
        [SerializeField, Min(0f)] private float speedX = 0.015f;
        [Tooltip("Vertical pull; larger than horizontal so falls are followed faster.")]
        [SerializeField, Min(0f)] private float speedY = 0.023f;
        [Tooltip("Share of the camera velocity kept per 60 Hz frame. Lower = stops sooner.")]
        [SerializeField, Range(0f, 1f)] private float baseFriction = 0.89f;
        [Tooltip("Friction removed per unit of tracking speed (fraction of the base friction).")]
        [SerializeField, Range(0f, 0.2f)] private float frictionPerSpeed = 0.027f;

        [Header("Room edges")]
        [Tooltip("The camera starts braking within this fraction of the view size from a room edge.")]
        [SerializeField, Range(0f, 0.5f)] private float brakeDistNearBounds = 0.1f;
        [Tooltip("Share of the velocity the brake removes at the edge itself.")]
        [SerializeField, Range(0f, 1f)] private float brakeStrength = 0.9f;

        [Header("Screen edge margins")]
        [Tooltip("The Disciple never comes closer than this to the left/right screen edge, u.")]
        [SerializeField, Min(0f)] private float edgeMarginSide = 5f;
        [Tooltip("The Disciple never comes closer than this to the top/bottom screen edge, u.")]
        [SerializeField, Min(0f)] private float edgeMarginVertical = 2f;

        [Header("Look down while falling")]
        [Tooltip("While falling below the ground last stood on, the camera target is lowered this far, u. 0 = off.")]
        [SerializeField, Min(0f)] private float lookDownMax = 3f;
        [Tooltip("Look-down starts once the feet are this far below that ground, u.")]
        [SerializeField, Min(0f)] private float lookDownTrigger = 0.5f;

        [Header("Cuts")]
        [Tooltip("A jump of the Disciple farther than this in one frame (teleport, respawn) cuts the camera instead of gliding, u.")]
        [SerializeField, Min(0.5f)] private float cutDistance = 5f;

        [Header("Screen shake and bump (GDD 2.10)")]
        [Tooltip("Per-axis cap on shake + bump, whole pixels.")]
        [SerializeField, Min(0)] private int shakeMaxPixels = 3;
        [Tooltip("Share of a bump kept per 60 Hz frame.")]
        [SerializeField, Range(0f, 1f)] private float bumpFriction = 0.85f;
        [SerializeField] private ShakePreset shakeHit = new ShakePreset(2, 0.15f);
        [SerializeField] private ShakePreset shakeHeavyHit = new ShakePreset(3, 0.2f);
        [SerializeField] private ShakePreset shakeCounter = new ShakePreset(1, 0.1f);
        [SerializeField] private ShakePreset shakeHardLanding = new ShakePreset(1, 0.1f, verticalOnly: true);
        [SerializeField] private ShakePreset shakeBossPhase = new ShakePreset(2, 0.25f);

        /// <summary>Visible width, u.</summary>
        public float ViewWidth => viewWidth;
        /// <summary>Visible height, u.</summary>
        public float ViewHeight => viewHeight;
        /// <summary>Offset from the Disciple's feet to the followed point, u.</summary>
        public Vector2 TargetOffset => targetOffset;
        /// <summary>Vertical dead zone while standing, fraction of the view height.</summary>
        public float DeadZonePctYGrounded => deadZonePctYGrounded;
        /// <summary>Look-down depth while falling, u.</summary>
        public float LookDownMax => lookDownMax;
        /// <summary>Fall below the last ground that starts the look-down, u.</summary>
        public float LookDownTrigger => lookDownTrigger;
        /// <summary>Distance that counts as a teleport, u.</summary>
        public float CutDistance => cutDistance;
        /// <summary>Per-axis cap on shake + bump, pixels.</summary>
        public int ShakeMaxPixels => shakeMaxPixels;
        /// <summary>Share of a bump kept per 60 Hz frame.</summary>
        public float BumpFriction => bumpFriction;

        /// <summary>The follow tuning as a settings struct.</summary>
        public FollowCameraSettings FollowSettings => new FollowCameraSettings
        {
            ViewWidth = viewWidth,
            ViewHeight = viewHeight,
            DeadZonePctX = deadZonePctX,
            DeadZonePctY = deadZonePctY,
            TrackingSpeed = trackingSpeed,
            SpeedX = speedX,
            SpeedY = speedY,
            BaseFriction = baseFriction,
            FrictionPerSpeed = frictionPerSpeed,
            BrakeDistNearBounds = brakeDistNearBounds,
            BrakeStrength = brakeStrength,
            EdgeMarginSide = edgeMarginSide,
            EdgeMarginVertical = edgeMarginVertical,
        };

        /// <summary>The preset for <paramref name="kind"/>.</summary>
        public ShakePreset Shake(ShakeKind kind) => kind switch
        {
            ShakeKind.Hit => shakeHit,
            ShakeKind.HeavyHit => shakeHeavyHit,
            ShakeKind.Counter => shakeCounter,
            ShakeKind.HardLanding => shakeHardLanding,
            ShakeKind.BossPhase => shakeBossPhase,
            _ => default,
        };
    }
}
