using UnityEngine;

namespace Sightless.Player
{
    /// <summary>How the Disciple comes back after a death (GDD 2.7, rule decided 09/12/2026).</summary>
    public enum RespawnKind
    {
        /// <summary>Tea left at death: back where it died (SafeGround after a pit or spikes), one charge used, enemies kept.</summary>
        InPlace,
        /// <summary>
        /// No Tea left in a scene without a dream loop (the sandboxes): back at the room's door, the room is reset (every
        /// enemy back, full health).
        /// </summary>
        RoomEntry,
        /// <summary>
        /// No Tea left in a scene with a dream loop (GDD 2.7, DEV-14): the screen darkens, the whole area is reset and the
        /// Disciple wakes at the Ash Shrine with full health and full Tea. A boss room follows the same rule.
        /// </summary>
        DreamWake,
        /// <summary>
        /// A point given by the level (the Prologue, GDD 5.2; LD-01 spec F): moved there, full health, Tea refilled, no
        /// charge used, the room not reset (the level resets its own enemies).
        /// </summary>
        Checkpoint,
    }

    /// <summary>The respawn decided at the moment of death.</summary>
    public readonly struct RespawnPlan
    {
        /// <summary>Which rule applies.</summary>
        public readonly RespawnKind Kind;
        /// <summary>Feet position to respawn at.</summary>
        public readonly Vector2 Position;
        /// <summary>True when the respawn uses a Tea charge.</summary>
        public bool ConsumesTea => Kind == RespawnKind.InPlace;
        /// <summary>True when the room is reset (enemies back at full health where they started).</summary>
        public bool ResetsRoom => Kind == RespawnKind.RoomEntry;
        /// <summary>True when every room of the area is reset (a <see cref="RespawnKind.DreamWake"/>).</summary>
        public bool ResetsArea => Kind == RespawnKind.DreamWake;
        /// <summary>True when Tea is refilled to its maximum (a <see cref="RespawnKind.Checkpoint"/> or a <see cref="RespawnKind.DreamWake"/>).</summary>
        public bool RefillsTea => Kind == RespawnKind.Checkpoint || Kind == RespawnKind.DreamWake;
        /// <summary>True when the player is moved (not for an in-place respawn after an enemy hit).</summary>
        public readonly bool Moves;

        /// <summary>Creates a plan.</summary>
        public RespawnPlan(RespawnKind kind, Vector2 position, bool moves)
        {
            Kind = kind;
            Position = position;
            Moves = moves;
        }

        /// <inheritdoc />
        public override string ToString() => $"{Kind} at ({Position.x:0.0}, {Position.y:0.0})";
    }

    /// <summary>
    /// The respawn rule of GDD 2.7 (decided 09/12/2026; dream loop DEV-14, 14/12/2026), as a pure function. Tea left: in
    /// place (SafeGround after a hazard), one charge used. None: wake at the Ash Shrine when the scene has a dream loop,
    /// otherwise the room's door. A boss room has no rule of its own.
    /// </summary>
    public static class RespawnRules
    {
        /// <summary>Decides the respawn for a death.</summary>
        /// <param name="teaChargesAtDeath">Tea charges left when health reached 0.</param>
        /// <param name="diedToHazard">The killing damage was a pit or spikes.</param>
        /// <param name="deathPoint">Where the Disciple stood.</param>
        /// <param name="safePoint">The SafeGround point chosen for that hazard (used only when <paramref name="diedToHazard"/>).</param>
        /// <param name="roomEntry">The door of the current room.</param>
        /// <param name="dreamWakePoint">The Ash Shrine's wake point when the scene has a dream loop, else null.</param>
        public static RespawnPlan Decide(int teaChargesAtDeath, bool diedToHazard, Vector2 deathPoint, Vector2 safePoint,
            Vector2 roomEntry, Vector2? dreamWakePoint = null)
        {
            if (teaChargesAtDeath <= 0)
                return dreamWakePoint.HasValue
                    ? new RespawnPlan(RespawnKind.DreamWake, dreamWakePoint.Value, true)
                    : new RespawnPlan(RespawnKind.RoomEntry, roomEntry, true);
            return diedToHazard
                ? new RespawnPlan(RespawnKind.InPlace, safePoint, true)
                : new RespawnPlan(RespawnKind.InPlace, deathPoint, false);
        }

        /// <summary>A respawn at <paramref name="point"/> given by the level (the Prologue): no penalty, Tea refilled.</summary>
        public static RespawnPlan Checkpoint(Vector2 point) => new RespawnPlan(RespawnKind.Checkpoint, point, true);
    }
}
