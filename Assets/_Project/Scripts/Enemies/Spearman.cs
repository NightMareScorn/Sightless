using Sightless.Combat;
using Sightless.Core;
using Sightless.Player;
using UnityEngine;

namespace Sightless.Enemies
{
    /// <summary>
    /// Spearman (GDD 2.3, 3.2, 5.6): 50 health, a single long thrust (3 u) that only a Dodge answers, facing
    /// either way (Parry or Strike → Hit, WrongResponse).
    /// <list type="bullet">
    /// <item>Perfect Dodge: on the ground the answering roll is sent toward the Spearman and far enough to come
    /// out behind it (user decision Q5-A, <see cref="PlayerMotor.RequestDodgeThrough"/>); the Spearman staggers
    /// 1.0 s with its back to the player (it keeps facing where the player was), and the first Strike is a
    /// Counter. In the air it only staggers.</item>
    /// <item>Partial Dodge: Opening 0.6 s.</item>
    /// <item>Either way the roll sound <c>sfx_dodge_spear</c> plays (the attack's own result sounds).</item>
    /// </list>
    /// </summary>
    public sealed class Spearman : RhythmEnemy
    {
        [Tooltip("Clearance behind the Spearman at the end of a Perfect roll (u). User decision Q5-A: 0.5.")]
        [SerializeField, Min(0f)] private float rollBehindMargin = 0.5f;

        [Tooltip("Placeholder spear shown on the side the Spearman faces (debug; the body is a plain box).")]
        [OptionalReference]
        [SerializeField] private Transform spear;

        private PlayerMotor _playerMotor;
        private int _facing = -1;

        /// <summary>1 facing right, -1 facing left (frozen during a Stagger: its back is to the player).</summary>
        public int Facing => _facing;

        protected override void Start()
        {
            base.Start();
            if (Combat != null && Combat.Player != null) _playerMotor = Combat.Player.GetComponent<PlayerMotor>();
        }

        protected override void OnPerfect(in JudgementRecord r, bool isLastHit)
        {
            if (_playerMotor != null)
            {
                float distance = _playerMotor.RequestDodgeThrough(Position.x, BodyHalfWidth, rollBehindMargin);
                Debug.Log(distance > 0f
                    ? $"[Spearman] {name}: roll sent through and behind ({distance:0.0} u)."
                    : $"[Spearman] {name}: Perfect Dodge in the air, no roll through.", this);
            }
            base.OnPerfect(r, isLastHit);
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            if (Vulnerability == null) return;
            if (!IsStaggered && Combat != null && Combat.Player != null)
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
