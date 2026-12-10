using Sightless.Combat;

namespace Sightless.CameraRig
{
    /// <summary>
    /// Which combat events shake the camera (GDD 2.10, GD-07; wired in LD-01 Q14), as pure rules:
    /// <list type="bullet">
    /// <item>The player really lost health to an enemy attack → <see cref="ShakeKind.Hit"/> (2 px, 0.15 s). A hit absorbed
    /// while invulnerable takes nothing and does not shake.</item>
    /// <item>A Counter landed → <see cref="ShakeKind.Counter"/> (1 px, 0.1 s).</item>
    /// <item>Nothing else: no shake for Perfect, Partial, an ordinary Strike, a Dodge, a tell, nor for a pit or spikes
    /// (not in the GD-07 table).</item>
    /// </list>
    /// A new shake replaces the running one and the total is capped at 3 px (<see cref="CameraShakeModel"/>).
    /// </summary>
    public static class CombatShakeRules
    {
        /// <summary>The shake for an enemy hit that took <paramref name="healthLost"/> health, or null.</summary>
        public static ShakeKind? ForPlayerDamage(int healthLost) => healthLost > 0 ? ShakeKind.Hit : (ShakeKind?)null;

        /// <summary>The shake for a player Strike that reached an enemy, or null (only a Counter shakes).</summary>
        public static ShakeKind? ForStrike(in StrikeOutcome outcome) =>
            outcome.WasCounter && !outcome.IsDirect && outcome.Damage > 0 ? ShakeKind.Counter : (ShakeKind?)null;
    }
}
