using System;
using UnityEngine;

namespace Sightless.Player
{
    /// <summary>
    /// Casts an axis-aligned box through the level. Abstracted so the mover can be unit
    /// tested without Unity physics; <see cref="Physics2DBoxCaster"/> is the game implementation.
    /// One-way platforms (GDD 2.1) only ever block a downward sweep that starts above them.
    /// </summary>
    public interface IBoxCaster
    {
        /// <summary>
        /// Sweeps a box of <paramref name="size"/> centred at <paramref name="center"/> along
        /// <paramref name="direction"/> (a unit axis vector) for <paramref name="distance"/>.
        /// Only solid geometry blocks; one-way platforms are ignored.
        /// </summary>
        /// <param name="hitDistance">Distance travelled before the nearest blocking hit.</param>
        /// <returns>True if something blocks the sweep.</returns>
        bool Cast(Vector2 center, Vector2 size, Vector2 direction, float distance, out float hitDistance);

        /// <summary>
        /// Sweeps the box straight down. Solids always block; one-way platforms block only
        /// when <paramref name="includeOneWay"/> is true and the box starts fully above them.
        /// </summary>
        /// <param name="hitDistance">Distance travelled before the nearest blocking hit.</param>
        /// <param name="hitIsOneWay">True if the nearest hit is a one-way platform and no solid is as near.</param>
        /// <returns>True if something blocks the sweep.</returns>
        bool CastDown(Vector2 center, Vector2 size, float distance, bool includeOneWay,
            out float hitDistance, out bool hitIsOneWay);
    }

    /// <summary>
    /// Outcome of one <see cref="KinematicMover2D.Move"/> call.
    /// </summary>
    public struct MoveResult
    {
        /// <summary>Collider centre after the move.</summary>
        public Vector2 Position;

        /// <summary>Ground lies directly under the collider (within skin) after the move.</summary>
        public bool Grounded;

        /// <summary>The ground under the collider is a one-way platform (holding Down drops through it).</summary>
        public bool GroundIsOneWay;

        /// <summary>A ceiling stopped upward movement.</summary>
        public bool HitCeiling;

        /// <summary>A wall stopped movement to the left.</summary>
        public bool HitWallLeft;

        /// <summary>A wall stopped movement to the right.</summary>
        public bool HitWallRight;

        /// <summary>A ceiling corner was avoided by nudging sideways.</summary>
        public bool CornerCorrected;

        /// <summary>A ledge top caught by the feet was climbed by popping up.</summary>
        public bool LedgePopped;
    }

    /// <summary>
    /// Moves a box collider through static geometry one axis at a time (horizontal, then
    /// vertical), stopping at walls with a small skin gap. Adds the two forgiving
    /// corrections of GDD 2.8: corner correction (rising into the edge of a ceiling
    /// nudges sideways) and ledge pop (feet catching a ledge top in the air step up).
    /// Also finds grabbable ledges (GDD 2.1) and lands on one-way platforms.
    /// </summary>
    public sealed class KinematicMover2D
    {
        private const float EPSILON = 1e-4f;

        private readonly IBoxCaster _caster;
        private readonly PlayerMovementConfig _config;
        private readonly Vector2 _castSize;
        private readonly Vector2 _colliderSize;

        /// <summary>Creates a mover for a box of <paramref name="colliderSize"/> units.</summary>
        public KinematicMover2D(IBoxCaster caster, Vector2 colliderSize, PlayerMovementConfig config)
        {
            _caster = caster ?? throw new ArgumentNullException(nameof(caster));
            _config = config != null ? config : throw new ArgumentNullException(nameof(config));

            float skin = config.SkinWidth;
            _colliderSize = colliderSize;
            _castSize = new Vector2(colliderSize.x - 2f * skin, colliderSize.y - 2f * skin);
        }

        /// <summary>
        /// Attempts to move the collider centred at <paramref name="center"/> by <paramref name="delta"/>.
        /// </summary>
        /// <param name="center">Collider centre before the move.</param>
        /// <param name="delta">Desired displacement, u.</param>
        /// <param name="airborne">True when not standing on ground; ledge pop only happens in the air.</param>
        /// <param name="includeOneWay">False while dropping through: one-way platforms do not hold the collider.</param>
        public MoveResult Move(Vector2 center, Vector2 delta, bool airborne, bool includeOneWay = true)
        {
            var result = new MoveResult();
            Vector2 pos = center;

            if (delta.x != 0f)
                pos = MoveHorizontal(pos, delta.x, airborne, ref result);

            if (delta.y > 0f)
                pos = MoveUp(pos, delta.y, delta.x, ref result);
            else
                pos = MoveDown(pos, -delta.y, includeOneWay, ref result);

            result.Position = pos;
            return result;
        }

        private Vector2 MoveHorizontal(Vector2 pos, float dx, bool airborne, ref MoveResult result)
        {
            float dir = Mathf.Sign(dx);
            float distance = Mathf.Abs(dx);
            var axis = new Vector2(dir, 0f);

            if (!CastAxis(pos, axis, distance, out float allowed))
                return pos + axis * distance;

            if (airborne && TryLedgePop(pos, axis, distance, out float pop))
            {
                result.LedgePopped = true;
                return pos + new Vector2(dir * distance, pop);
            }

            if (dir > 0f) result.HitWallRight = true;
            else result.HitWallLeft = true;
            return pos + axis * allowed;
        }

        private Vector2 MoveUp(Vector2 pos, float dy, float dx, ref MoveResult result)
        {
            if (!CastAxis(pos, Vector2.up, dy, out float allowed))
                return pos + new Vector2(0f, dy);

            if (TryCornerCorrection(pos, dy, dx, out float shift))
            {
                result.CornerCorrected = true;
                return pos + new Vector2(shift, dy);
            }

            result.HitCeiling = true;
            return pos + new Vector2(0f, allowed);
        }

        private Vector2 MoveDown(Vector2 pos, float dy, bool includeOneWay, ref MoveResult result)
        {
            // Always probe a little further than the move so standing still still reports ground.
            float skin = _config.SkinWidth;
            if (_caster.CastDown(pos, _castSize, dy + 2f * skin, includeOneWay, out float hit, out bool oneWay))
            {
                result.Grounded = true;
                result.GroundIsOneWay = oneWay;
                return pos - new Vector2(0f, Mathf.Clamp(hit - skin, 0f, dy));
            }

            return pos - new Vector2(0f, dy);
        }

        /// <summary>
        /// Looks for a ledge the Disciple can grab (GDD 2.1): a wall right in front on
        /// <paramref name="direction"/> whose top lies within
        /// <see cref="PlayerMovementConfig.LedgeGrabReach"/> of the hands (the top of the
        /// collider), with room to rise and to stand on the ledge. Only solids count;
        /// one-way platforms are never grabbed.
        /// </summary>
        /// <param name="center">Collider centre now.</param>
        /// <param name="direction">1 for a wall on the right, -1 on the left.</param>
        /// <param name="standCenter">Collider centre standing on the ledge, the end of the climb.</param>
        public bool TryFindLedge(Vector2 center, int direction, out Vector2 standCenter)
        {
            standCenter = center;
            if (direction == 0)
                return false;

            float skin = _config.SkinWidth;
            float reach = _config.LedgeGrabReach;
            var side = new Vector2(direction > 0 ? 1f : -1f, 0f);

            // 1. A wall right in front (the mover leaves the inner box one skin away from it).
            if (!_caster.Cast(center, _castSize, side, 3f * skin, out _))
                return false;

            // 2. Room to rise until the feet clear the highest grabbable ledge top (hands + reach).
            float rise = _colliderSize.y + reach + skin;
            if (_caster.Cast(center, _castSize, Vector2.up, rise + skin, out _))
                return false;
            Vector2 raised = center + Vector2.up * rise;

            // 3. Room to move over the ledge far enough for the whole collider to stand on it.
            float over = _colliderSize.x + 2f * skin;
            if (_caster.Cast(raised, _castSize, side, over + skin, out _))
                return false;
            Vector2 above = raised + side * over;

            // 4. The ledge top must also be no lower than hands - reach.
            if (!_caster.Cast(above, _castSize, Vector2.down, 2f * reach + 2f * skin, out float hit))
                return false;

            standCenter = above - new Vector2(0f, Mathf.Max(0f, hit - skin));
            return true;
        }

        /// <summary>
        /// Rising into a ceiling: look for the smallest sideways shift (up to the configured
        /// distance) that is free and lets the full upward move through.
        /// </summary>
        private bool TryCornerCorrection(Vector2 pos, float dy, float dx, out float shift)
        {
            float first = dx < 0f ? -1f : 1f;
            float max = _config.CornerCorrectionDistance + EPSILON;
            float skin = _config.SkinWidth;

            for (float offset = _config.CorrectionStep; offset <= max; offset += _config.CorrectionStep)
            {
                for (int i = 0; i < 2; i++)
                {
                    float dir = i == 0 ? first : -first;
                    var side = new Vector2(dir, 0f);
                    if (_caster.Cast(pos, _castSize, side, offset + skin, out _))
                        continue;
                    if (_caster.Cast(pos + side * offset, _castSize, Vector2.up, dy + skin, out _))
                        continue;

                    shift = dir * offset;
                    return true;
                }
            }

            shift = 0f;
            return false;
        }

        /// <summary>
        /// Blocked sideways in the air: look for the smallest upward pop (up to the configured
        /// height) after which the full sideways move is free.
        /// </summary>
        private bool TryLedgePop(Vector2 pos, Vector2 axis, float distance, out float pop)
        {
            float max = _config.LedgePopHeight + EPSILON;
            float skin = _config.SkinWidth;

            for (float offset = _config.CorrectionStep; offset <= max; offset += _config.CorrectionStep)
            {
                if (_caster.Cast(pos, _castSize, Vector2.up, offset + skin, out _))
                    break; // ceiling above: raising further cannot help
                if (_caster.Cast(pos + new Vector2(0f, offset), _castSize, axis, distance + skin, out _))
                    continue;

                pop = offset;
                return true;
            }

            pop = 0f;
            return false;
        }

        /// <summary>Casts the inner box and converts the hit to how far the full collider may move.</summary>
        private bool CastAxis(Vector2 pos, Vector2 axis, float distance, out float allowed)
        {
            float skin = _config.SkinWidth;
            if (_caster.Cast(pos, _castSize, axis, distance + skin, out float hit))
            {
                allowed = Mathf.Clamp(hit - skin, 0f, distance);
                return true;
            }

            allowed = distance;
            return false;
        }
    }
}
