using System.Collections.Generic;
using UnityEngine;

namespace Sightless.Prologue
{
    /// <summary>What the Elder is doing.</summary>
    public enum ElderMode
    {
        /// <summary>Behind the Disciple.</summary>
        Follow,
        /// <summary>Walking to, or standing at, a fixed x.</summary>
        Hold,
    }

    /// <summary>
    /// Where the Elder goes (LD-01 spec C), as pure logic. It only walks along the ground, on the stretches of ground it can
    /// reach without jumping (<see cref="Segments"/>: x ranges of free ground, worked out from the map by the builder):
    /// <list type="bullet">
    /// <item><see cref="ElderMode.Follow"/>: about <see cref="PrologueSettings.elderFollowDistance"/> behind the Disciple
    /// (by the way the Disciple faces). When that spot is off its stretch (a roof, the far side of the cart) it waits at
    /// the nearest point of its stretch. When the Disciple is farther than <see cref="PrologueSettings.elderTeleportDistance"/>
    /// (off screen) and the spot behind it is on some stretch, it appears there at once.</item>
    /// <item><see cref="ElderMode.Hold"/>: walks (or runs) to a fixed x and stays (near an arena's left wall, 157 in beat 6,
    /// between the Disciple and the Sect Leader in beat 8).</item>
    /// <item><see cref="PushBack"/> moves it back at once (beat 6); <see cref="Place"/> puts it anywhere (respawn, jumps).</item>
    /// </list>
    /// No collision with anyone: it is never hit and never blocks.
    /// </summary>
    public sealed class ElderFollowModel
    {
        private const float ARRIVE = 0.02f;
        /// <summary>
        /// At rest, a spot closer than this (u) is not worth a step (ART-05 playtest): the Disciple's standing feet move by
        /// float steps (1.5e-5 u at x ≥ 128), and following each of them made the Elder walk and turn every frame. Once
        /// walking it still goes all the way to the exact spot.
        /// </summary>
        private const float SETTLE = 0.01f;
        /// <summary>A step longer than this (u) in one frame counts as walking.</summary>
        private const float MOVED = 1e-4f;
        private readonly List<Vector2> _segments = new List<Vector2>();
        private float _speed;

        /// <summary>Creates a model at <paramref name="x"/>, following.</summary>
        /// <param name="segments">Walkable x ranges for the Elder's centre (min, max). Empty: anywhere.</param>
        /// <param name="settings">Distances and speeds.</param>
        /// <param name="x">Start x.</param>
        public ElderFollowModel(IEnumerable<Vector2> segments, PrologueSettings settings, float x)
        {
            if (segments != null)
                foreach (Vector2 s in segments)
                    _segments.Add(s.x <= s.y ? s : new Vector2(s.y, s.x));
            Settings = settings;
            X = x;
            _speed = settings.elderWalkSpeed;
        }

        /// <summary>Distances and speeds (may change live).</summary>
        public PrologueSettings Settings { get; set; }
        /// <summary>Walkable stretches.</summary>
        public IReadOnlyList<Vector2> Segments => _segments;
        /// <summary>Current x.</summary>
        public float X { get; private set; }
        /// <summary>Current mode.</summary>
        public ElderMode Mode { get; private set; } = ElderMode.Follow;
        /// <summary>The x held in <see cref="ElderMode.Hold"/>.</summary>
        public float HoldX { get; private set; }
        /// <summary>1 facing right, −1 left.</summary>
        public int Facing { get; private set; } = 1;
        /// <summary>True when the last step moved.</summary>
        public bool IsMoving { get; private set; }
        /// <summary>True when the last step was an instant move behind the Disciple.</summary>
        public bool Teleported { get; private set; }

        /// <summary>Follows the Disciple (walking speed).</summary>
        public void Follow()
        {
            Mode = ElderMode.Follow;
            _speed = Settings.elderWalkSpeed;
        }

        /// <summary>Walks (or runs, <paramref name="run"/>) to <paramref name="x"/> and stays there.</summary>
        public void Hold(float x, bool run = false)
        {
            Mode = ElderMode.Hold;
            HoldX = x;
            _speed = run ? Settings.elderRunSpeed : Settings.elderWalkSpeed;
        }

        /// <summary>Walks to <paramref name="x"/> at <paramref name="speed"/> u/s and stays (beat 7: ahead into the hall).</summary>
        public void Hold(float x, float speed)
        {
            _holdSteps = 0;
            Mode = ElderMode.Hold;
            HoldX = x;
            _speed = Mathf.Max(0.01f, speed);
        }

        /// <summary>
        /// True in a hold once a step after it stood still: at its x, or as near as its stretch of ground allows (never
        /// waits forever for a spot it cannot reach).
        /// </summary>
        public bool ReachedHold => Mode == ElderMode.Hold && _holdSteps > 0 && !IsMoving;

        private int _holdSteps;

        /// <summary>Turns to <paramref name="direction"/> (sign); a hold keeps it until it moves.</summary>
        public void Face(int direction)
        {
            if (direction != 0) Facing = direction < 0 ? -1 : 1;
        }

        /// <summary>Puts the Elder at <paramref name="x"/> at once; a hold moves there too.</summary>
        public void Place(float x)
        {
            X = x;
            if (Mode == ElderMode.Hold) HoldX = x;
        }

        /// <summary>Pushed <paramref name="distance"/> u at once toward <paramref name="direction"/> (−1 left); holds there.</summary>
        public void PushBack(float distance, int direction = -1)
        {
            X += Mathf.Sign(direction == 0 ? -1 : direction) * Mathf.Max(0f, distance);
            if (Mode == ElderMode.Hold) HoldX = X;
        }

        /// <summary>The spot the Elder wants in follow mode: behind the Disciple.</summary>
        public float FollowTarget(float discipleX, int discipleFacing) =>
            discipleX - (discipleFacing < 0 ? -1f : 1f) * Settings.elderFollowDistance;

        /// <summary>True when <paramref name="x"/> is on a walkable stretch.</summary>
        public bool IsWalkable(float x) => _segments.Count == 0 || SegmentOf(x) >= 0;

        /// <summary>One frame: returns the new x.</summary>
        public float Step(float discipleX, int discipleFacing, float deltaTime)
        {
            Teleported = false;
            if (Mode == ElderMode.Hold) _holdSteps++;
            float previous = X;
            float target = Mode == ElderMode.Hold ? HoldX : FollowTarget(discipleX, discipleFacing);

            if (Mode == ElderMode.Follow && Mathf.Abs(discipleX - X) > Settings.elderTeleportDistance && IsWalkable(target))
            {
                X = target;
                Teleported = true;
            }
            else
            {
                int seg = SegmentOf(X);
                float reachable = seg >= 0 ? Mathf.Clamp(target, _segments[seg].x, _segments[seg].y) : target;
                bool settled = !IsMoving && Mathf.Abs(reachable - X) < SETTLE;
                if (!settled) X = Mathf.MoveTowards(X, reachable, _speed * Mathf.Max(0f, deltaTime));
            }

            // Above float noise at any x of the map (1.5e-5 u at x ≥ 128): a remainder step after arriving is not a walk.
            IsMoving = Mathf.Abs(X - previous) > MOVED;
            if (IsMoving) Facing = X > previous ? 1 : -1;
            else if (Mathf.Abs(discipleX - X) > ARRIVE && Mode == ElderMode.Follow) Facing = discipleX > X ? 1 : -1;
            return X;
        }

        private int SegmentOf(float x)
        {
            if (_segments.Count == 0) return -1;
            for (int i = 0; i < _segments.Count; i++)
                if (x >= _segments[i].x - 1e-4f && x <= _segments[i].y + 1e-4f) return i;
            return -1;
        }
    }
}
