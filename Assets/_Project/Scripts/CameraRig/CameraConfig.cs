using System;
using UnityEngine;

namespace Sightless.CameraRig
{
    /// <summary>One screen-shake preset (GDD 2.10): amplitude in whole pixels, linear decay, no repeat.</summary>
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

    /// <summary>
    /// Camera rules of GDD 2.10 (GD-07). Values are in world units (u) and seconds; the
    /// Cinemachine screen fractions are derived from them by <see cref="CameraFramingMath"/>.
    /// Asset: Assets/_Project/Data/Config/CameraConfig.asset.
    /// </summary>
    [CreateAssetMenu(menuName = "Sightless/Camera Config", fileName = "CameraConfig")]
    public sealed class CameraConfig : ScriptableObject
    {
        [Header("View (GDD 2.10)")]
        [Tooltip("Visible width, u. 640 px / 32 PPU = 20.")]
        [SerializeField, Min(1f)] private float viewWidth = 20f;
        [Tooltip("Visible height, u. 360 px / 32 PPU = 11.25.")]
        [SerializeField, Min(1f)] private float viewHeight = 11.25f;

        [Header("Framing")]
        [Tooltip("The Disciple's feet sit this far below the screen centre, u (more room above for the double jump).")]
        [SerializeField] private float feetBelowCenter = 1f;
        [Tooltip("Horizontal dead zone, u (total width).")]
        [SerializeField, Min(0f)] private float deadZoneWidth = 1f;
        [Tooltip("Vertical dead zone, u (total height). A normal jump stays inside it.")]
        [SerializeField, Min(0f)] private float deadZoneHeight = 4f;
        [Tooltip("The Disciple never comes closer than this to the left/right screen edge, u.")]
        [SerializeField, Min(0f)] private float hardMarginSide = 5f;
        [Tooltip("The Disciple never comes closer than this to the top/bottom screen edge, u.")]
        [SerializeField, Min(0f)] private float hardMarginVertical = 2f;
        [Tooltip("Follow damping, s: x horizontal, y vertical.")]
        [SerializeField] private Vector2 damping = new Vector2(0.15f, 0.35f);

        [Header("Look-ahead (horizontal, by velocity)")]
        [Tooltip("Look-ahead = horizontal velocity × this, s. 9 u/s × 0.22 ≈ 2 u.")]
        [SerializeField, Min(0f)] private float lookaheadTime = 0.22f;
        [Tooltip("Look-ahead never exceeds this, u (a roll would otherwise reach ~2.9 u).")]
        [SerializeField, Min(0f)] private float lookaheadMax = 2.5f;
        [Tooltip("Time to reach ~95% of the look-ahead target, s.")]
        [SerializeField, Min(0f)] private float lookaheadSettleTime = 0.3f;

        [Header("Cuts")]
        [Tooltip("A jump of the Disciple farther than this in one frame (teleport, respawn) cuts the camera instead of sliding, u.")]
        [SerializeField, Min(0.5f)] private float cutDistance = 5f;

        [Header("Screen shake (GDD 2.10)")]
        [Tooltip("Per-axis cap on any shake, whole pixels.")]
        [SerializeField, Min(0)] private int shakeMaxPixels = 3;
        [SerializeField] private ShakePreset shakeHit = new ShakePreset(2, 0.15f);
        [SerializeField] private ShakePreset shakeHeavyHit = new ShakePreset(3, 0.2f);
        [SerializeField] private ShakePreset shakeCounter = new ShakePreset(1, 0.1f);
        [SerializeField] private ShakePreset shakeHardLanding = new ShakePreset(1, 0.1f, verticalOnly: true);
        [SerializeField] private ShakePreset shakeBossPhase = new ShakePreset(2, 0.25f);

        /// <summary>Visible width, u.</summary>
        public float ViewWidth => viewWidth;
        /// <summary>Visible height, u.</summary>
        public float ViewHeight => viewHeight;
        /// <summary>Feet below screen centre, u.</summary>
        public float FeetBelowCenter => feetBelowCenter;
        /// <summary>Horizontal dead zone, u.</summary>
        public float DeadZoneWidth => deadZoneWidth;
        /// <summary>Vertical dead zone, u.</summary>
        public float DeadZoneHeight => deadZoneHeight;
        /// <summary>Minimum distance to the side edges, u.</summary>
        public float HardMarginSide => hardMarginSide;
        /// <summary>Minimum distance to the top/bottom edges, u.</summary>
        public float HardMarginVertical => hardMarginVertical;
        /// <summary>Follow damping (x horizontal, y vertical), s.</summary>
        public Vector2 Damping => damping;
        /// <summary>Look-ahead time, s.</summary>
        public float LookaheadTime => lookaheadTime;
        /// <summary>Look-ahead cap, u.</summary>
        public float LookaheadMax => lookaheadMax;
        /// <summary>Look-ahead settle time, s.</summary>
        public float LookaheadSettleTime => lookaheadSettleTime;
        /// <summary>Distance that counts as a teleport, u.</summary>
        public float CutDistance => cutDistance;
        /// <summary>Per-axis shake cap, pixels.</summary>
        public int ShakeMaxPixels => shakeMaxPixels;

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
}
