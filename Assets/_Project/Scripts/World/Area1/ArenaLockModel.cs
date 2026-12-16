using UnityEngine;

namespace Sightless.World
{
    /// <summary>Where the lock of an arena is in a loop.</summary>
    public enum ArenaLockState
    {
        /// <summary>Doors open, the fight has not started.</summary>
        Waiting,
        /// <summary>Doors closed until every enemy is dead.</summary>
        Locked,
        /// <summary>Every enemy dead: doors open for the rest of the loop.</summary>
        Cleared,
    }

    /// <summary>
    /// The rules of an arena that locks behind the Disciple (GDD 5.4, R10; LD-02 spec E), as pure logic. The doors close when
    /// the feet stand on the arena floor, far enough from both ends that no door closes on the body; jumping in over the
    /// ledge locks only on landing. They open when every enemy is dead, and stay open until <see cref="Reset"/> (the dream
    /// loop). Dying with Tea left changes nothing: the doors stay closed.
    /// </summary>
    public sealed class ArenaLockModel
    {
        private const float FLOOR_SLACK = 0.1f; // feet rest a skin above or below the floor, u

        private readonly Rect _arena;
        private readonly float _edgeMargin;

        /// <param name="arena">The inside of the arena (u): its bottom is the floor.</param>
        /// <param name="edgeMargin">The feet must be this far from the left and right ends to lock (u).</param>
        public ArenaLockModel(Rect arena, float edgeMargin)
        {
            _arena = arena;
            _edgeMargin = edgeMargin;
        }

        /// <summary>Now.</summary>
        public ArenaLockState State { get; private set; } = ArenaLockState.Waiting;
        /// <summary>True while the doors are closed.</summary>
        public bool DoorsClosed => State == ArenaLockState.Locked;

        /// <summary>One step. Returns true when the state changed.</summary>
        public bool Step(Vector2 feet, bool grounded, bool allEnemiesDead)
        {
            ArenaLockState before = State;
            if (State != ArenaLockState.Cleared && allEnemiesDead) State = ArenaLockState.Cleared;
            else if (State == ArenaLockState.Waiting && grounded && IsInside(feet)) State = ArenaLockState.Locked;
            return State != before;
        }

        /// <summary>Back to the start of a loop: doors open, the fight ahead.</summary>
        public void Reset() => State = ArenaLockState.Waiting;

        private bool IsInside(Vector2 feet) =>
            feet.y >= _arena.yMin - FLOOR_SLACK && feet.y <= _arena.yMax
            && feet.x >= _arena.xMin + _edgeMargin && feet.x <= _arena.xMax - _edgeMargin;
    }
}
