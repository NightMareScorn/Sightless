using UnityEngine;

namespace Sightless.Player
{
    /// <summary>
    /// A level that decides where the Disciple comes back after a death (the Prologue, GDD 5.2; LD-01 spec F). When
    /// <see cref="PlayerHealth"/> has one and it gives a point, the death becomes a <see cref="RespawnKind.Checkpoint"/>:
    /// moved there, full health, Tea refilled, no charge used, the room not reset (the level resets its own enemies).
    /// </summary>
    public interface IRespawnOverride
    {
        /// <summary>
        /// Asked at the moment of death. Returns true with the feet position to respawn at, or false to use the normal rule
        /// (<see cref="RespawnRules.Decide"/>).
        /// </summary>
        bool TryGetRespawnPoint(out Vector2 feet);
    }
}
