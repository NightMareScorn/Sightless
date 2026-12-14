using Sightless.Core;
using UnityEngine;

namespace Sightless.Enemies
{
    /// <summary>
    /// Spearman (GDD 2.3, 3.2, 5.6; DEV-28): 80 health, combos of 1–2 long thrusts (3 u) 0.6 s apart, answered by a Parry
    /// facing it like every ordinary attack. Its Tell 1 spins the spear once per thrust.
    /// Everything is the shared <see cref="RhythmEnemy"/> behaviour: Perfect on the last thrust → Stagger 1.0 s and the
    /// first Strike is a Counter; Perfect on the first of two → blocked, the second comes; Partial on the last → Opening
    /// 0.6 s. The roll pulled through and out behind it (the old Perfect Dodge) is gone, and so is its back turned to the
    /// player during a Stagger: it faces like the others.
    /// </summary>
    public sealed class Spearman : RhythmEnemy
    {
        [Tooltip("Placeholder spear shown on the side the Spearman faces (debug; the body is a plain box).")]
        [OptionalReference]
        [SerializeField] private Transform spear;

        /// <summary>1 facing right, -1 facing left (<see cref="RhythmEnemy.FacingDirection"/>).</summary>
        public int Facing => FacingDirection;

        protected override void LateUpdate()
        {
            base.LateUpdate();
            int facing = FacingDirection;
            if (Body != null) Body.flipX = facing < 0;
            if (spear != null)
            {
                Vector3 p = spear.localPosition;
                spear.localPosition = new Vector3(Mathf.Abs(p.x) * facing, p.y, p.z);
            }
        }
    }
}
