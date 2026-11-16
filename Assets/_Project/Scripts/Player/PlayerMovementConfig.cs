using UnityEngine;

namespace Sightless.Player
{
    /// <summary>
    /// Every tunable value of the Disciple's movement, so playtests can retune it
    /// without touching code. Defaults are the starting values of GDD 2.1 (run, jump, ledge,
    /// one-way platforms, hard landing), GDD 2.2 (roll and air-dash) and GDD 2.8 (hidden assists). Units: 1 u = 1 tile = 32 px; seconds; u/s; u/s².
    /// </summary>
    [CreateAssetMenu(fileName = "PlayerMovementConfig", menuName = "Sightless/Player Movement Config")]
    public sealed class PlayerMovementConfig : ScriptableObject
    {
        [Header("Run (GDD 2.1)")]
        [Tooltip("Top horizontal speed, u/s.")]
        [SerializeField, Min(0f)] private float maxRunSpeed = 9f;
        [Tooltip("Ground acceleration toward top speed, u/s². 120 reaches 9 u/s in 0.075 s.")]
        [SerializeField, Min(0f)] private float groundAcceleration = 120f;
        [Tooltip("Ground deceleration when releasing or reversing, u/s². 180 stops 9 u/s in 0.05 s.")]
        [SerializeField, Min(0f)] private float groundDeceleration = 180f;
        [Tooltip("Air acceleration, u/s².")]
        [SerializeField, Min(0f)] private float airAcceleration = 80f;
        [Tooltip("Air deceleration when releasing or reversing, u/s². Low so momentum carries.")]
        [SerializeField, Min(0f)] private float airDeceleration = 40f;

        [Header("Jump (GDD 2.1)")]
        [Tooltip("Height of a full ground jump, u.")]
        [SerializeField, Min(0.01f)] private float jumpHeight = 3.5f;
        [Tooltip("Time from take-off to the apex of a full ground jump, s.")]
        [SerializeField, Min(0.01f)] private float jumpTimeToApex = 0.38f;
        [Tooltip("Extra height of the double jump, u.")]
        [SerializeField, Min(0f)] private float doubleJumpHeight = 2.5f;
        [Tooltip("Air jumps allowed per time the Disciple leaves the ground.")]
        [SerializeField, Min(0)] private int airJumps = 1;
        [Tooltip("Variable jump: upward speed is multiplied by this when the button is released early.")]
        [SerializeField, Range(0f, 1f)] private float jumpCutMultiplier = 0.45f;

        [Header("Fall (GDD 2.1)")]
        [Tooltip("Gravity multiplier while falling, so the fall is faster than the rise.")]
        [SerializeField, Min(0f)] private float fallGravityMultiplier = 1.8f;
        [Tooltip("Terminal fall speed, u/s.")]
        [SerializeField, Min(0f)] private float maxFallSpeed = 20f;
        [Tooltip("Gravity multiplier near the apex (GDD 2.1: × 0.5 while |vy| < 2 u/s), whether or not jump is held.")]
        [SerializeField, Min(0f)] private float apexHangGravityMultiplier = 0.5f;
        [Tooltip("Apex hang applies while |vertical speed| is below this, u/s.")]
        [SerializeField, Min(0f)] private float apexHangSpeedThreshold = 2f;

        [Header("Hidden assists (GDD 2.8)")]
        [Tooltip("Time after walking off a ledge during which a ground jump is still allowed, s.")]
        [SerializeField, Min(0f)] private float coyoteTime = 0.10f;
        [Tooltip("Coyote time inside a HazardAssistZone (near pits and spikes), s.")]
        [SerializeField, Min(0f)] private float coyoteTimeNearHazard = 0.13f;
        [Tooltip("A jump pressed this long before landing still fires on landing, s.")]
        [SerializeField, Min(0f)] private float jumpBufferTime = 0.12f;
        [Tooltip("Rising into a ceiling corner nudges the Disciple sideways by up to this, u.")]
        [SerializeField, Min(0f)] private float cornerCorrectionDistance = 0.25f;
        [Tooltip("Feet catching a ledge top in the air pop up by up to this, u.")]
        [SerializeField, Min(0f)] private float ledgePopHeight = 0.2f;

        [Header("Hard landing (GDD 2.1)")]
        [Tooltip("A fall from higher than this (peak to landing) staggers the Disciple, u. No fall damage.")]
        [SerializeField, Min(0f)] private float hardLandingHeight = 8f;
        [Tooltip("Length of the hard-landing stagger, s. Movement and jumping are locked.")]
        [SerializeField, Min(0f)] private float hardLandingStunTime = 0.25f;
        [Tooltip("A Dodge pressed this close to touchdown (before or after) rolls instead of staggering, s. GDD: 'Dodge right as you land'.")]
        [SerializeField, Min(0f)] private float hardLandingDodgeWindow = 0.10f;

        [Header("Ledge grab (GDD 2.1)")]
        [Tooltip("Auto-grab when the hands (top of the collider) are within this distance of a ledge top, above or below, u.")]
        [SerializeField, Min(0f)] private float ledgeGrabReach = 0.3f;
        [Tooltip("Time to climb from the grab to standing on the ledge, s.")]
        [SerializeField, Min(0.01f)] private float ledgeClimbTime = 0.2f;
        [Tooltip("Share of the climb spent rising before moving over the ledge (0-1).")]
        [SerializeField, Range(0.05f, 0.95f)] private float ledgeClimbRiseFraction = 0.5f;

        [Header("One-way platforms (GDD 2.1)")]
        [Tooltip("Hold Down this long while standing on a one-way platform to drop through it, s (GDD 2.9). Short taps of Down never drop.")]
        [SerializeField, Min(0f)] private float dropThroughHoldTime = 0.3f;
        [Tooltip("After a drop-through, one-way platforms are ignored for this long, s.")]
        [SerializeField, Min(0f)] private float dropThroughTime = 0.2f;

        [Header("Dodge: roll on the ground (GDD 2.2)")]
        [Tooltip("Distance covered by a roll, u.")]
        [SerializeField, Min(0f)] private float rollDistance = 4f;
        [Tooltip("Duration of a roll, s.")]
        [SerializeField, Min(0.01f)] private float rollDuration = 0.3f;
        [Tooltip("Invulnerability from the start of a roll, s.")]
        [SerializeField, Min(0f)] private float rollInvulnerableTime = 0.2f;
        [Tooltip("Jump cancels the roll during this final fraction of its duration (0 = never, 1 = always). Earlier jump presses stay buffered.")]
        [SerializeField, Range(0f, 1f)] private float rollJumpCancelFraction = 0.33f;

        [Header("Dodge: air-dash (GDD 2.2)")]
        [Tooltip("Horizontal distance of an air-dash, u.")]
        [SerializeField, Min(0f)] private float airDashDistance = 3.5f;
        [Tooltip("Duration of an air-dash, s. Gravity is off during it.")]
        [SerializeField, Min(0.01f)] private float airDashDuration = 0.15f;
        [Tooltip("Invulnerability from the start of an air-dash, s.")]
        [SerializeField, Min(0f)] private float airDashInvulnerableTime = 0.12f;
        [Tooltip("Air-dashes allowed per time the Disciple leaves the ground.")]
        [SerializeField, Min(0)] private int airDashes = 1;

        [Header("Dodge: shared (GDD 2.2)")]
        [Tooltip("Time after a roll or air-dash ends before the next Dodge can start, s.")]
        [SerializeField, Min(0f)] private float dodgeCooldown = 0.35f;

        [Header("Collision")]
        [Tooltip("Gap kept between the collider and walls so casts start outside them, u.")]
        [SerializeField, Min(0.001f)] private float skinWidth = 0.015f;
        [Tooltip("Search step for corner correction and ledge pop, u. 1/32 u = 1 pixel.")]
        [SerializeField, Min(0.001f)] private float correctionStep = 1f / 32f;

        /// <summary>Top horizontal speed, u/s.</summary>
        public float MaxRunSpeed => maxRunSpeed;
        /// <summary>Ground acceleration, u/s².</summary>
        public float GroundAcceleration => groundAcceleration;
        /// <summary>Ground deceleration, u/s².</summary>
        public float GroundDeceleration => groundDeceleration;
        /// <summary>Air acceleration, u/s².</summary>
        public float AirAcceleration => airAcceleration;
        /// <summary>Air deceleration, u/s².</summary>
        public float AirDeceleration => airDeceleration;
        /// <summary>Full ground jump height, u.</summary>
        public float JumpHeight => jumpHeight;
        /// <summary>Time to the apex of a full ground jump, s.</summary>
        public float JumpTimeToApex => jumpTimeToApex;
        /// <summary>Extra height of the double jump, u.</summary>
        public float DoubleJumpHeight => doubleJumpHeight;
        /// <summary>Air jumps per time the Disciple leaves the ground.</summary>
        public int AirJumps => airJumps;
        /// <summary>Multiplier on upward speed when jump is released early.</summary>
        public float JumpCutMultiplier => jumpCutMultiplier;
        /// <summary>Gravity multiplier while falling.</summary>
        public float FallGravityMultiplier => fallGravityMultiplier;
        /// <summary>Terminal fall speed, u/s.</summary>
        public float MaxFallSpeed => maxFallSpeed;
        /// <summary>Gravity multiplier near the apex (|vy| below the threshold), held or not.</summary>
        public float ApexHangGravityMultiplier => apexHangGravityMultiplier;
        /// <summary>Apex hang applies below this |vertical speed|, u/s.</summary>
        public float ApexHangSpeedThreshold => apexHangSpeedThreshold;
        /// <summary>Coyote time, s.</summary>
        public float CoyoteTime => coyoteTime;
        /// <summary>Coyote time near hazards, s.</summary>
        public float CoyoteTimeNearHazard => coyoteTimeNearHazard;
        /// <summary>Jump buffer window, s.</summary>
        public float JumpBufferTime => jumpBufferTime;
        /// <summary>Maximum sideways nudge when rising into a ceiling corner, u.</summary>
        public float CornerCorrectionDistance => cornerCorrectionDistance;
        /// <summary>Maximum upward pop when feet catch a ledge in the air, u.</summary>
        public float LedgePopHeight => ledgePopHeight;
        /// <summary>Fall height above which landing staggers, u.</summary>
        public float HardLandingHeight => hardLandingHeight;
        /// <summary>Length of the hard-landing stagger, s.</summary>
        public float HardLandingStunTime => hardLandingStunTime;
        /// <summary>Dodge window around touchdown that replaces the stagger with a roll, s.</summary>
        public float HardLandingDodgeWindow => hardLandingDodgeWindow;
        /// <summary>Hands-to-ledge distance for an automatic grab, u.</summary>
        public float LedgeGrabReach => ledgeGrabReach;
        /// <summary>Climb time from grab to standing on the ledge, s.</summary>
        public float LedgeClimbTime => ledgeClimbTime;
        /// <summary>Share of the climb spent rising before moving over, 0-1.</summary>
        public float LedgeClimbRiseFraction => ledgeClimbRiseFraction;
        /// <summary>How long Down must be held on a one-way platform to drop through it, s (GDD 2.9).</summary>
        public float DropThroughHoldTime => dropThroughHoldTime;
        /// <summary>How long one-way platforms are ignored after a drop-through, s.</summary>
        public float DropThroughTime => dropThroughTime;
        /// <summary>Roll distance, u.</summary>
        public float RollDistance => rollDistance;
        /// <summary>Roll duration, s.</summary>
        public float RollDuration => rollDuration;
        /// <summary>Roll invulnerability from its start, s.</summary>
        public float RollInvulnerableTime => rollInvulnerableTime;
        /// <summary>Final fraction of the roll during which Jump cancels it, 0-1.</summary>
        public float RollJumpCancelFraction => rollJumpCancelFraction;
        /// <summary>Air-dash distance, u.</summary>
        public float AirDashDistance => airDashDistance;
        /// <summary>Air-dash duration, s.</summary>
        public float AirDashDuration => airDashDuration;
        /// <summary>Air-dash invulnerability from its start, s.</summary>
        public float AirDashInvulnerableTime => airDashInvulnerableTime;
        /// <summary>Air-dashes per time the Disciple leaves the ground.</summary>
        public int AirDashes => airDashes;
        /// <summary>Cooldown after a roll or air-dash ends, s.</summary>
        public float DodgeCooldown => dodgeCooldown;
        /// <summary>Constant roll speed: distance / duration, u/s (4 / 0.3 = 13.3).</summary>
        public float RollSpeed => rollDistance / rollDuration;
        /// <summary>Constant air-dash speed: distance / duration, u/s (3.5 / 0.15 = 23.3).</summary>
        public float AirDashSpeed => airDashDistance / airDashDuration;

        /// <summary>Collision skin, u.</summary>
        public float SkinWidth => skinWidth;
        /// <summary>Search step for corner correction and ledge pop, u.</summary>
        public float CorrectionStep => correctionStep;

        /// <summary>Base gravity derived from jump height and time to apex: g = 2h / t² (tech doc 3, row 2.1).</summary>
        public float Gravity => 2f * jumpHeight / (jumpTimeToApex * jumpTimeToApex);

        /// <summary>Take-off speed of a ground jump: v0 = 2h / t.</summary>
        public float JumpVelocity => 2f * jumpHeight / jumpTimeToApex;

        /// <summary>Take-off speed of the double jump under base gravity: v = √(2 g h).</summary>
        public float DoubleJumpVelocity => Mathf.Sqrt(2f * Gravity * doubleJumpHeight);
    }
}
