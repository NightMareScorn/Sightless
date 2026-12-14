using Sightless.Combat;
using Sightless.Core;
using Sightless.Player;
using UnityEngine;

namespace Sightless.Enemies
{
    /// <summary>
    /// Spearman (GDD 2.3, 3.2, 5.6): 80 health, a single long thrust (3 u) that only a Dodge answers, facing
    /// either way (Parry or Strike → Hit, WrongResponse).
    /// <list type="bullet">
    /// <item>Perfect Dodge: the Spearman staggers 1.0 s and the first Strike is a Counter. When the roll points
    /// at the Spearman and it is at most 4 u away (GDD 5.6, DEV-07 S3), the roll is pulled through and out behind
    /// it (<see cref="PlayerMotor.RequestDodgeThrough"/>), and the Spearman has its back to the player (it keeps
    /// facing where the player was). Rolling away, from farther, or in the air: the normal roll or air-dash.</item>
    /// <item>Partial Dodge: Opening 0.6 s.</item>
    /// <item>Either way the roll sound <c>sfx_dodge_spear</c> plays (the attack's own result sounds).</item>
    /// </list>
    /// </summary>
    public sealed class Spearman : RhythmEnemy
    {
        [Tooltip("Clearance behind the Spearman at the end of a Perfect roll (u). User decision Q5-A: 0.5.")]
        [SerializeField, Min(0f)] private float rollBehindMargin = 0.5f;

        [Tooltip("A Perfect roll is pulled through only when the Spearman is at most this far (centre to centre, u) " +
                 "and the roll points at it. GDD 5.6: 4.")]
        [SerializeField, Min(0f)] private float maxPullDistance = 4f;

        [Tooltip("Placeholder spear shown on the side the Spearman faces (debug; the body is a plain box).")]
        [OptionalReference]
        [SerializeField] private Transform spear;

        private PlayerMotor _playerMotor;
        private IncomingAttack _pulledThrough;
        private int _facing = -1;

        /// <summary>
        /// A Perfect Dodge was pulled through and out behind this Spearman (the Prologue's "Behind him! Strike!", LD-01).
        /// </summary>
        public event System.Action<Spearman> PulledThrough;

        /// <summary>1 facing right, -1 facing left (frozen during a Stagger: its back is to the player).</summary>
        public int Facing => _facing;

        /// <inheritdoc />
        public override int FacingDirection => _facing;

        protected override void Start()
        {
            base.Start();
            if (Combat != null && Combat.Player != null) _playerMotor = Combat.Player.GetComponent<PlayerMotor>();
        }

        /// <summary>The roll is pulled at the press, not when the thrust lands: it has to start that way.</summary>
        protected override void OnAnswered(in JudgementRecord r)
        {
            if (r.Result != CombatResult.Perfect || _playerMotor == null) return;
            float distance = _playerMotor.RequestDodgeThrough(Position.x, BodyHalfWidth, rollBehindMargin,
                maxPullDistance);
            Debug.Log(distance > 0f
                ? $"[Spearman] {name}: roll sent through and behind ({distance:0.0} u)."
                : $"[Spearman] {name}: Perfect Dodge, normal roll (away, farther than {maxPullDistance:0.#} u, or in the air).", this);
            if (distance <= 0f) return;
            _pulledThrough = r.Attack;
            PulledThrough?.Invoke(this);
        }

        /// <summary>A roll pulled through the Spearman answers its thrust wherever it ends up (GDD 5.6).</summary>
        public override ReachReport ReachAt(IncomingAttack a, float playerX)
        {
            ReachReport r = base.ReachAt(a, playerX);
            return a != null && ReferenceEquals(a, _pulledThrough) ? r.AsPulledThrough() : r;
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            if (Vulnerability == null) return;
            if (!IsStaggered && FacingOverride != 0 && LiveAttackCount == 0)
            {
                _facing = FacingOverride; // its AI's way (DEV-25: the way it walks on patrol)
            }
            else if (!IsStaggered && Combat != null && Combat.Player != null)
            {
                float dx = Combat.Player.position.x - transform.position.x;
                if (Mathf.Abs(dx) > 0.01f) _facing = dx < 0f ? -1 : 1;
            }
            if (Body != null) Body.flipX = _facing < 0;
            if (spear != null)
            {
                Vector3 p = spear.localPosition;
                spear.localPosition = new Vector3(Mathf.Abs(p.x) * _facing, p.y, p.z);
            }
        }
    }
}
