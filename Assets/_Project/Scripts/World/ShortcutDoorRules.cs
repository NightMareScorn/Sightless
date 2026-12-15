using System;
using UnityEngine;

namespace Sightless.World
{
    /// <summary>The side of a shortcut door the Disciple stands on.</summary>
    public enum DoorSide
    {
        /// <summary>West of the door.</summary>
        Left = -1,
        /// <summary>East of the door.</summary>
        Right = 1,
    }

    /// <summary>What the Disciple's feet against a shortcut door do in one step.</summary>
    public enum DoorContact
    {
        /// <summary>Nothing.</summary>
        None,
        /// <summary>Against the open side: the door opens, for good.</summary>
        Open,
        /// <summary>Pushing against the locked side: rattle (at most once per cooldown).</summary>
        LockedRattle,
    }

    /// <summary>
    /// A shortcut door (GDD 5.4: R4 ↔ R11; DEV-14 spec C, Q6) as plain C#. Closed, it blocks both sides. The feet against the
    /// face of its open side (within <see cref="Reach"/> u, on its floor) open it for good, no key needed. Against the
    /// locked side it only rattles, and only while the player pushes towards it, at most once every
    /// <see cref="RattleCooldownSeconds"/>. Once open it never closes.
    /// </summary>
    public sealed class ShortcutDoorModel
    {
        /// <summary>How close the body must be to a face (u). 0.6.</summary>
        public float Reach = 0.6f;
        /// <summary>Feet within this of the door's bottom count as its floor (u).</summary>
        public float FloorTolerance = 0.5f;
        /// <summary>Seconds between two rattles. 1.5.</summary>
        public double RattleCooldownSeconds = 1.5;
        /// <summary>Input x beyond this counts as pushing.</summary>
        public float PushThreshold = 0.1f;

        /// <summary>Creates a closed door.</summary>
        public ShortcutDoorModel(DoorSide openSide) => OpenSide = openSide;

        /// <summary>The side it opens from.</summary>
        public DoorSide OpenSide { get; }
        /// <summary>True once opened.</summary>
        public bool IsOpen { get; private set; }
        /// <summary>When it last rattled (−∞ before).</summary>
        public double LastRattle { get; private set; } = double.NegativeInfinity;

        /// <summary>Opens it without a touch (state carried from an earlier loop).</summary>
        public void ForceOpen() => IsOpen = true;

        /// <summary>
        /// The side whose face the body touches (within <see cref="Reach"/> u, on the door's floor), or null.
        /// </summary>
        public DoorSide? TouchedSide(Rect door, Rect body, float feetY)
        {
            if (Math.Abs(feetY - door.yMin) > FloorTolerance) return null;
            float right = body.xMin - door.xMax;
            if (right >= -0.05f && right <= Reach) return DoorSide.Right;
            float left = door.xMin - body.xMax;
            if (left >= -0.05f && left <= Reach) return DoorSide.Left;
            return null;
        }

        /// <summary>
        /// One step at <paramref name="now"/>: the body box, the feet y and the horizontal input. Returns what happened.
        /// </summary>
        public DoorContact Step(Rect door, Rect body, float feetY, float moveX, double now)
        {
            if (IsOpen) return DoorContact.None;
            DoorSide? side = TouchedSide(door, body, feetY);
            if (!side.HasValue) return DoorContact.None;
            if (side.Value == OpenSide)
            {
                IsOpen = true;
                return DoorContact.Open;
            }
            // Locked side: only when walking into it (towards the door: right of it, pushing left).
            bool pushing = side.Value == DoorSide.Right ? moveX < -PushThreshold : moveX > PushThreshold;
            if (!pushing || now < LastRattle + RattleCooldownSeconds - 1e-9) return DoorContact.None;
            LastRattle = now;
            return DoorContact.LockedRattle;
        }
    }
}
