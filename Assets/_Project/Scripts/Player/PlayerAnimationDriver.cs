using UnityEngine;

namespace Sightless.Player
{
    /// <summary>
    /// ART-03: feeds <see cref="PlayerMotor"/> state into the Disciple's Animator
    /// (Disciple.controller, built by PlayerAnimatorBuilder) and flips the sprite to the
    /// facing direction. Read-only toward the motor: it never changes movement.
    /// Put the Animator on the same GameObject as the SpriteRenderer.
    /// </summary>
    public sealed class PlayerAnimationDriver : MonoBehaviour
    {
        /// <summary>Animator float: |Velocity.x| in u/s.</summary>
        public const string SPEED_X = "SpeedX";
        /// <summary>Animator float: Velocity.y in u/s.</summary>
        public const string VELOCITY_Y = "VelocityY";
        /// <summary>Animator int: 1 rising, 0 apex, -1 falling (see <see cref="AirPhase"/>).</summary>
        public const string AIR_PHASE = "AirPhase";
        /// <summary>Animator bool: standing on ground.</summary>
        public const string GROUNDED = "Grounded";

        private static readonly int SpeedXId = Animator.StringToHash(SPEED_X);
        private static readonly int VelocityYId = Animator.StringToHash(VELOCITY_Y);
        private static readonly int AirPhaseId = Animator.StringToHash(AIR_PHASE);
        private static readonly int GroundedId = Animator.StringToHash(GROUNDED);

        [Tooltip("Motor to read. Defaults to the PlayerMotor on this object or a parent.")]
        [SerializeField] private PlayerMotor motor;

        [Tooltip("Animator using Disciple.controller. Defaults to one on this object or a child.")]
        [SerializeField] private Animator animator;

        [Tooltip("Renderer flipped to face left. Defaults to the Animator's SpriteRenderer.")]
        [SerializeField] private SpriteRenderer spriteRenderer;

        private void Reset() => ResolveReferences();

        private void Awake() => ResolveReferences();

        private void ResolveReferences()
        {
            if (motor == null) motor = GetComponentInParent<PlayerMotor>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (spriteRenderer == null && animator != null) spriteRenderer = animator.GetComponent<SpriteRenderer>();
        }

        private void LateUpdate()
        {
            if (motor == null || animator == null || !motor.enabled || motor.Config == null) return;

            Vector2 v = motor.Velocity;
            animator.SetFloat(SpeedXId, AnimationSpeedX(v, motor.ScriptedWalkSpeed));
            animator.SetFloat(VelocityYId, v.y);
            animator.SetInteger(AirPhaseId, AirPhase(v.y, motor.Config.ApexHangSpeedThreshold));
            animator.SetBool(GroundedId, motor.IsGrounded);

            if (spriteRenderer != null) spriteRenderer.flipX = motor.FacingDirection < 0;
        }

        /// <summary>
        /// Horizontal speed shown by the animation: a scripted walk's speed while one moves the frozen Disciple (the motor's
        /// own velocity is 0 then), else |<paramref name="velocity"/>.x|.
        /// </summary>
        public static float AnimationSpeedX(Vector2 velocity, float scriptedWalkSpeed) =>
            scriptedWalkSpeed > 0f ? scriptedWalkSpeed : Mathf.Abs(velocity.x);

        /// <summary>
        /// Air phase from vertical speed: inside ±<paramref name="apexBand"/> (the motor's apex-hang
        /// threshold) is the apex, above it rising, below it falling.
        /// </summary>
        public static int AirPhase(float velocityY, float apexBand)
        {
            if (velocityY > apexBand) return 1;
            if (velocityY < -apexBand) return -1;
            return 0;
        }
    }
}
