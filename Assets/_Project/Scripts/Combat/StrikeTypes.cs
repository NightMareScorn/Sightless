namespace Sightless.Combat
{
    /// <summary>Which player Strike landed (GDD 2.5).</summary>
    public enum StrikeKind
    {
        /// <summary>One of the three ground combo hits (10 / 10 / 18).</summary>
        Combo = 0,
        /// <summary>The single air Strike (10).</summary>
        Air = 1,
        /// <summary>The Counter: first Strike into a Stagger (35, i-frames for the whole move).</summary>
        Counter = 2,
    }

    /// <summary>The damage window an enemy is in when a Strike lands (GDD 2.5, GD-09).</summary>
    public enum VulnerabilityState
    {
        /// <summary>
        /// No window: an ordinary enemy takes normal damage (GDD v2.2 2.5); an enemy that guards outside the windows (the
        /// boss) takes 0, see <see cref="StrikeOutcome.Guarded"/>.
        /// </summary>
        Normal = 0,
        /// <summary>"Hở" (0.6 s after a Partial or a dodge of the last hit): normal damage.</summary>
        Opening = 1,
        /// <summary>Stagger after a Perfect (1.0 s): the first Strike is a Counter, then normal damage.</summary>
        Staggered = 2,
    }

    /// <summary>What one Strike did to one enemy.</summary>
    public readonly struct StrikeOutcome
    {
        /// <summary>Health actually removed (0 when guarded or already dead).</summary>
        public readonly int Damage;
        /// <summary>True when this Strike used the enemy's Counter for the current Stagger.</summary>
        public readonly bool WasCounter;
        /// <summary>The window the enemy was in when the Strike became Active.</summary>
        public readonly VulnerabilityState State;
        /// <summary>True when this hit brought the enemy to 0 health.</summary>
        public readonly bool Killed;
        /// <summary>
        /// True for damage that is not a player Strike and ignores the windows (the reflected darts): never guarded.
        /// </summary>
        public readonly bool IsDirect;
        /// <summary>
        /// True when the enemy guarded the Strike: outside both windows on an enemy that guards there (the boss rule,
        /// <c>DamageWindowSettings.GuardsOutsideWindows</c>). 0 damage, the guarded sound. Never for direct damage, never for
        /// an ordinary enemy.
        /// </summary>
        public readonly bool Guarded;

        /// <summary>Creates an outcome.</summary>
        public StrikeOutcome(int damage, bool wasCounter, VulnerabilityState state, bool killed = false,
            bool isDirect = false, bool guarded = false)
        {
            Damage = damage;
            WasCounter = wasCounter;
            State = state;
            Killed = killed;
            IsDirect = isDirect;
            Guarded = guarded && !isDirect;
        }

        /// <summary>A Strike the enemy guarded (0 damage, boss rule).</summary>
        public static StrikeOutcome GuardedStrike(VulnerabilityState state) =>
            new StrikeOutcome(0, false, state, guarded: true);

        /// <summary>Damage that is not a Strike (the reflected darts, DEV-07 V1), in whatever window the enemy is in.</summary>
        public static StrikeOutcome Direct(int applied, VulnerabilityState state, bool killed) =>
            new StrikeOutcome(applied, false, state, killed, isDirect: true);

        /// <summary>Copy with the damage actually removed and whether it killed.</summary>
        public StrikeOutcome WithApplied(int applied, bool killed) =>
            new StrikeOutcome(applied, WasCounter, State, killed, IsDirect, Guarded);

        /// <inheritdoc />
        public override string ToString()
        {
            if (IsDirect) return $"{Damage} dmg (not a Strike)" + (Killed ? ", killed" : string.Empty);
            if (Guarded) return "guarded (0)";
            string counter = WasCounter ? " COUNTER" : string.Empty;
            string kill = Killed ? ", killed" : string.Empty;
            return $"{Damage} dmg{counter} in {State}{kill}";
        }
    }
}
