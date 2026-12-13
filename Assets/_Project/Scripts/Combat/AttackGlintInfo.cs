namespace Sightless.Combat
{
    /// <summary>
    /// The moment the eye is told "now" for one enemy attack (DEV-27, GDD v2.2 3.1 and 4.1): a fixed lead before T, the same
    /// for every attack and every enemy (0.25 s), independent of the attack's Tell 2 sound offset. Raised by
    /// <see cref="CombatDirector.AttackGlintDue"/>; the Tell glint above the enemy listens to it.
    /// </summary>
    public readonly struct AttackGlintInfo
    {
        /// <summary>The enemy.</summary>
        public readonly IStrikeTarget Source;
        /// <summary>The attack.</summary>
        public readonly AttackSpec Spec;
        /// <summary>Side of the player the attack comes from.</summary>
        public readonly CombatSide Side;
        /// <summary>When the glint starts (T − lead), dsp seconds.</summary>
        public readonly double GlintTime;
        /// <summary>T of the attack, dsp seconds.</summary>
        public readonly double ActiveTime;
        /// <summary>True for the last hit of the combo (a single attack is its own last hit).</summary>
        public readonly bool IsLastHit;

        /// <summary>Creates an event.</summary>
        public AttackGlintInfo(IStrikeTarget source, AttackSpec spec, CombatSide side, double glintTime, double activeTime,
            bool isLastHit)
        {
            Source = source;
            Spec = spec;
            Side = side;
            GlintTime = glintTime;
            ActiveTime = activeTime;
            IsLastHit = isLastHit;
        }

        /// <summary>Debug text, e.g. "Saber Bandit Saber glint at 12.345 (T 12.595)".</summary>
        public override string ToString() =>
            $"{Source?.DisplayName ?? "?"} {Spec.Name} glint at {GlintTime:0.000} (T {ActiveTime:0.000})";
    }
}
