using System.Collections.Generic;
using UnityEngine;

namespace Sightless.Combat
{
    /// <summary>
    /// Where the player's Strike reaches (plan Q8): a box from the player's centre forward
    /// <c>reach</c> units in the facing direction, <c>height</c> units tall from the feet. A target is hit when
    /// its body box overlaps it. Pure maths, unit-tested.
    /// </summary>
    public static class StrikeReach
    {
        /// <summary>
        /// True when a target body (feet at <paramref name="targetFeet"/>, half width
        /// <paramref name="targetHalfWidth"/>, height <paramref name="targetHeight"/>) overlaps the Strike box of a
        /// player at <paramref name="playerFeet"/> facing <paramref name="facing"/> (sign).
        /// </summary>
        public static bool Hits(Vector2 playerFeet, int facing, float reach, float height,
            Vector2 targetFeet, float targetHalfWidth, float targetHeight)
        {
            float dir = facing < 0 ? -1f : 1f;
            float boxMin = Mathf.Min(playerFeet.x, playerFeet.x + dir * reach);
            float boxMax = Mathf.Max(playerFeet.x, playerFeet.x + dir * reach);
            float bodyMin = targetFeet.x - targetHalfWidth;
            float bodyMax = targetFeet.x + targetHalfWidth;
            if (bodyMax < boxMin || bodyMin > boxMax) return false;

            float top = playerFeet.y + height;
            float targetTop = targetFeet.y + targetHeight;
            return targetTop >= playerFeet.y && targetFeet.y <= top;
        }

        /// <summary><see cref="Hits(Vector2,int,float,float,Vector2,float,float)"/> for an <see cref="IStrikeTarget"/>.</summary>
        public static bool Hits(Vector2 playerFeet, int facing, float reach, float height, IStrikeTarget target) =>
            target != null && Hits(playerFeet, facing, reach, height, target.Position, target.BodyHalfWidth, target.BodyHeight);

        /// <summary>
        /// Strikes every living target in reach (first Active frame of <paramref name="strike"/>) and returns how many it
        /// landed on. <paramref name="scratch"/> takes a copy of the targets first (one that dies leaves the director's
        /// list); a target that is dead by its turn, killed earlier in the frame, is skipped and not counted (DEV-07 V1).
        /// </summary>
        public static int StrikeAll(IReadOnlyList<IStrikeTarget> targets, List<IStrikeTarget> scratch, Vector2 playerFeet,
            int facing, float reach, float height, StrikeInfo strike, int ordinaryDamage)
        {
            scratch.Clear();
            for (int i = 0; i < targets.Count; i++)
                if (targets[i].IsAlive && Hits(playerFeet, facing, reach, height, targets[i]))
                    scratch.Add(targets[i]);

            int landed = 0;
            foreach (IStrikeTarget target in scratch)
                if (target.IsAlive
                    && target.TryReceiveStrike(strike.Kind, strike.Move.Damage, ordinaryDamage, strike.ActiveTime, out _))
                    landed++;
            scratch.Clear();
            return landed;
        }
    }
}
