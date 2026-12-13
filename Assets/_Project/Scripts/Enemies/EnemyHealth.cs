using System;

namespace Sightless.Enemies
{
    /// <summary>
    /// Health of one enemy (GDD v2.2 5.6: Saber Bandit 70, Spearman 80, Dart Thrower 40). Plain C#.
    /// Damage clamps at 0 and <see cref="Died"/> is raised exactly once per life.
    /// </summary>
    public sealed class EnemyHealth
    {
        /// <summary>Creates a full health pool.</summary>
        public EnemyHealth(int max)
        {
            if (max <= 0) throw new ArgumentOutOfRangeException(nameof(max), "max health must be positive");
            Max = max;
            Current = max;
        }

        /// <summary>Raised once when health reaches 0.</summary>
        public event Action Died;

        /// <summary>Full health.</summary>
        public int Max { get; private set; }

        /// <summary>Health left, 0..Max.</summary>
        public int Current { get; private set; }

        /// <summary>True at 0 health.</summary>
        public bool IsDead => Current <= 0;

        /// <summary>
        /// Removes up to <paramref name="amount"/> health. Returns the health actually removed
        /// (0 when dead already or the amount is not positive).
        /// </summary>
        public int TakeDamage(int amount)
        {
            if (amount <= 0 || IsDead) return 0;
            int removed = Math.Min(amount, Current);
            Current -= removed;
            if (Current == 0) Died?.Invoke();
            return removed;
        }

        /// <summary>Back to full health (respawn), optionally with a new maximum.</summary>
        public void Reset(int? max = null)
        {
            if (max.HasValue)
            {
                if (max.Value <= 0) throw new ArgumentOutOfRangeException(nameof(max), "max health must be positive");
                Max = max.Value;
            }
            Current = Max;
        }
    }
}
