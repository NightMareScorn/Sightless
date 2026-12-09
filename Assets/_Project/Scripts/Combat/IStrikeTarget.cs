using UnityEngine;

namespace Sightless.Combat
{
    /// <summary>
    /// Something the player's Strike can hit: an enemy registered with the <see cref="CombatDirector"/>.
    /// The target judges the Strike against its own damage windows.
    /// </summary>
    public interface IStrikeTarget
    {
        /// <summary>Name for logs and the debug readout.</summary>
        string DisplayName { get; }

        /// <summary>Feet position in world units.</summary>
        Vector2 Position { get; }

        /// <summary>Half the body width (u): the Strike reaches the body's near edge.</summary>
        float BodyHalfWidth { get; }

        /// <summary>Body height (u) above <see cref="Position"/>.</summary>
        float BodyHeight { get; }

        /// <summary>False once dead or despawned.</summary>
        bool IsAlive { get; }

        /// <summary>True while staggered with its Counter not used yet.</summary>
        bool CanBeCountered(double t);

        /// <summary>
        /// A Strike whose first Active frame is at <paramref name="activeTime"/> reached this target.
        /// <paramref name="outcome"/> says what it did (0 damage when the target guards). Returns false, with nothing
        /// reported, when the target is dead already (killed earlier in the same frame, DEV-07 V1).
        /// </summary>
        /// <param name="kind">Which Strike.</param>
        /// <param name="damage">Damage of the move.</param>
        /// <param name="ordinaryDamage">Damage of a Counter move that is not a Counter for this target.</param>
        /// <param name="activeTime">First Active frame on the game clock.</param>
        /// <param name="outcome">What the Strike did; default when it returns false.</param>
        bool TryReceiveStrike(StrikeKind kind, int damage, int ordinaryDamage, double activeTime, out StrikeOutcome outcome);
    }
}
