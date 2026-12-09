using Sightless.Combat;

namespace Sightless.Enemies
{
    /// <summary>
    /// Everything that takes health from one enemy, in one place (DEV-07 V1). Plain C#.
    /// <para>
    /// Death is final inside the call that brings health to 0: from then on <see cref="IsDead"/> is true and every
    /// later hit in the same frame (a Strike becoming Active after the reflected darts killed, or darts arriving after a
    /// Strike killed) does nothing and reports nothing, whatever order the frame runs them in.
    /// </para>
    /// </summary>
    public sealed class EnemyDamage
    {
        /// <summary>Wraps a health pool and the damage windows that a Strike is judged against.</summary>
        public EnemyDamage(EnemyHealth health, EnemyVulnerability vulnerability)
        {
            Health = health ?? throw new System.ArgumentNullException(nameof(health));
            Vulnerability = vulnerability ?? throw new System.ArgumentNullException(nameof(vulnerability));
        }

        /// <summary>Health.</summary>
        public EnemyHealth Health { get; }

        /// <summary>Damage windows (GDD 2.5).</summary>
        public EnemyVulnerability Vulnerability { get; }

        /// <summary>True from the call that brought health to 0.</summary>
        public bool IsDead => Health.IsDead;

        /// <summary>
        /// A player Strike whose first Active frame is at <paramref name="activeTime"/>. Returns false, with nothing
        /// changed (not even the Counter), when the enemy is already dead.
        /// </summary>
        public bool TryStrike(StrikeKind kind, int damage, int ordinaryDamage, double activeTime, out StrikeOutcome outcome)
        {
            outcome = default;
            if (IsDead) return false;
            StrikeOutcome resolved = Vulnerability.ResolveStrike(kind, damage, ordinaryDamage, activeTime);
            int applied = Health.TakeDamage(resolved.Damage);
            outcome = resolved.WithApplied(applied, Health.IsDead);
            return true;
        }

        /// <summary>
        /// Damage that ignores the windows (the Dart Thrower's reflected darts) at <paramref name="now"/>. Returns false,
        /// with nothing changed, when the enemy is already dead.
        /// </summary>
        public bool TryTakeDirect(int amount, double now, out StrikeOutcome outcome)
        {
            outcome = default;
            if (IsDead) return false;
            int applied = Health.TakeDamage(amount);
            outcome = StrikeOutcome.Direct(applied, Vulnerability.StateAt(now), Health.IsDead);
            return true;
        }
    }
}
