using System;
using UnityEngine;

namespace Sightless.Prologue
{
    /// <summary>
    /// An enemy running into arena A from the right (LD-01 fix 1 A; plan Q-F2, Q-F3): a block sliding left at a steady
    /// speed, chasing the Disciple's current x, until it stands <see cref="StopDistance"/> from it (its attack reach − 0.5 u),
    /// never right of <see cref="MaxStopX"/> (the Spearman: at least 5 u behind it to the right wall). It may slide back
    /// right if the Disciple walks right, but not past <see cref="MaxStopX"/>. Plain C#; the director moves the transform
    /// while the enemy is held (out of the fight: no turns, no combos, a Strike passes through).
    /// </summary>
    public sealed class PrologueEntrance
    {
        /// <summary>Starts at <paramref name="fromX"/>.</summary>
        public PrologueEntrance(PrologueEnemy enemy, float fromX, float stopDistance, float speed, float maxStopX)
        {
            if (speed <= 0f) throw new ArgumentOutOfRangeException(nameof(speed));
            Enemy = enemy;
            X = fromX;
            StopDistance = Mathf.Max(0f, stopDistance);
            Speed = speed;
            MaxStopX = maxStopX;
        }

        /// <summary>Who runs in.</summary>
        public PrologueEnemy Enemy { get; }
        /// <summary>Feet x now.</summary>
        public float X { get; private set; }
        /// <summary>Distance to the Disciple where it stops (u).</summary>
        public float StopDistance { get; }
        /// <summary>Running speed (u/s).</summary>
        public float Speed { get; }
        /// <summary>The right-most x it may stop at.</summary>
        public float MaxStopX { get; }
        /// <summary>True once it stands where it should.</summary>
        public bool Arrived { get; private set; }

        /// <summary>Where it would stop for a Disciple at <paramref name="playerX"/>.</summary>
        public float StopX(float playerX) => Mathf.Min(playerX + StopDistance, MaxStopX);

        /// <summary>Moves toward <see cref="StopX"/> for <paramref name="deltaTime"/>; returns <see cref="Arrived"/>.</summary>
        public bool Step(float playerX, float deltaTime)
        {
            if (Arrived) return true;
            float target = StopX(playerX);
            float step = Speed * Mathf.Max(0f, deltaTime);
            if (Mathf.Abs(target - X) <= step)
            {
                X = target;
                Arrived = true;
            }
            else
            {
                X += Mathf.Sign(target - X) * step;
            }
            return Arrived;
        }
    }
}
