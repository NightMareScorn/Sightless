using UnityEngine;

namespace Sightless.CameraRig
{
    /// <summary>Tuning of <see cref="FollowCameraModel"/>. Distances in units (u).</summary>
    public struct FollowCameraSettings
    {
        /// <summary>Visible width, u.</summary>
        public float ViewWidth;
        /// <summary>Visible height, u.</summary>
        public float ViewHeight;
        /// <summary>Horizontal dead zone, fraction of the view width (each side of the focus).</summary>
        public float DeadZonePctX;
        /// <summary>Vertical dead zone, fraction of the view height (each side of the focus).</summary>
        public float DeadZonePctY;
        /// <summary>Speed multiplier of the tracking (1 = reference feel).</summary>
        public float TrackingSpeed;
        /// <summary>Horizontal pull per 60 Hz frame, per unit of distance beyond the dead zone.</summary>
        public float SpeedX;
        /// <summary>Vertical pull per 60 Hz frame; larger than <see cref="SpeedX"/> so falls are followed faster.</summary>
        public float SpeedY;
        /// <summary>Velocity kept per 60 Hz frame before the tracking-speed correction.</summary>
        public float BaseFriction;
        /// <summary>Friction removed per unit of tracking speed (fraction of <see cref="BaseFriction"/>).</summary>
        public float FrictionPerSpeed;
        /// <summary>The camera brakes within this fraction of the view size from a room edge.</summary>
        public float BrakeDistNearBounds;
        /// <summary>How much of the velocity the brake removes at the edge itself (0..1).</summary>
        public float BrakeStrength;
        /// <summary>The subject never comes closer than this to the left/right screen edge, u.</summary>
        public float EdgeMarginSide;
        /// <summary>The subject never comes closer than this to the top/bottom screen edge, u.</summary>
        public float EdgeMarginVertical;

        /// <summary>
        /// The values of the reference camera (deepnight gameBase <c>Camera.hx</c>, by the lead
        /// developer of Dead Cells) for a 20 × 11.25 u view, plus this project's edge margins.
        /// </summary>
        public static FollowCameraSettings Reference => new FollowCameraSettings
        {
            ViewWidth = 20f,
            ViewHeight = 11.25f,
            DeadZonePctX = 0.04f,
            DeadZonePctY = 0.10f,
            TrackingSpeed = 1f,
            SpeedX = 0.015f,
            SpeedY = 0.023f,
            BaseFriction = 0.89f,
            FrictionPerSpeed = 0.027f,
            BrakeDistNearBounds = 0.1f,
            BrakeStrength = 0.9f,
            EdgeMarginSide = 5f,
            EdgeMarginVertical = 2f,
        };
    }

    /// <summary>
    /// Dead Cells-style follow camera, pure logic. A port of the tracking in deepnight's gameBase
    /// <c>Camera.hx</c> (the public camera of Dead Cells' lead developer, also used in his
    /// "Game feel" demo and Nuclear Blaze):
    /// <list type="bullet">
    /// <item>the camera has a focus point and a velocity; it is never set to the target directly;</item>
    /// <item>while the target is farther than the dead zone from the focus, the velocity is pulled
    /// toward it in proportion to the distance (a spring), on each axis separately;</item>
    /// <item>the velocity loses a fixed share every frame (friction), so the camera glides and
    /// settles without overshoot;</item>
    /// <item>near a room edge the friction rises (the camera brakes instead of hitting the edge),
    /// and the shown focus is clamped so the view never leaves the room; a room smaller than the
    /// view is centred on that axis.</item>
    /// </list>
    /// Differences from the reference: units instead of pixels; a time step longer than one 60 Hz
    /// frame is split up; the pull is never negative (the reference pushes the camera slightly away
    /// while the target is between 1× and 1.25× the dead zone); all four edges brake equally; and the
    /// subject is kept at least a margin away from the screen edges (GDD 2.10).
    /// </summary>
    public sealed class FollowCameraModel
    {
        /// <summary>The reference multiplies the distance by this before subtracting the dead zone.</summary>
        public const float PULL_FACTOR = 0.8f;

        private const float REFERENCE_FPS = 60f;

        /// <summary>Tuning; may be changed at any time.</summary>
        public FollowCameraSettings Settings;

        /// <summary>Unclamped focus, u. It may leave the room; <see cref="Focus"/> is what is shown.</summary>
        public Vector2 RawFocus { get; private set; }

        /// <summary>Focus after clamping to the room: the camera position, u.</summary>
        public Vector2 Focus { get; private set; }

        /// <summary>Velocity, u per 60 Hz frame.</summary>
        public Vector2 Velocity { get; private set; }

        /// <param name="settings">Tuning.</param>
        public FollowCameraModel(FollowCameraSettings settings) => Settings = settings;

        /// <summary>The target may rest this far from the focus without the camera moving, u (x, y).</summary>
        public Vector2 RestDistance => new Vector2(
            Settings.DeadZonePctX * Settings.ViewWidth, Settings.DeadZonePctY * Settings.ViewHeight) / PULL_FACTOR;

        /// <summary>Puts the camera on <paramref name="target"/> at once (cut): no glide, no velocity.</summary>
        public void SnapTo(Vector2 target, Rect? bounds)
        {
            RawFocus = target;
            Velocity = Vector2.zero;
            Focus = Clamp(RawFocus, bounds);
        }

        /// <summary>Advances the camera and returns <see cref="Focus"/>.</summary>
        /// <param name="target">Point to follow (the subject plus any offset).</param>
        /// <param name="subject">Point that must stay inside the edge margins (the Disciple's feet).</param>
        /// <param name="bounds">Room bounds, or null for none.</param>
        /// <param name="deltaTime">Frame time, s.</param>
        public Vector2 Step(Vector2 target, Vector2 subject, Rect? bounds, float deltaTime)
        {
            float tmod = Mathf.Max(0f, deltaTime) * REFERENCE_FPS;
            while (tmod > 1e-6f)
            {
                float step = Mathf.Min(1f, tmod);
                StepOnce(target, bounds, step);
                tmod -= step;
            }

            RawFocus = KeepInsideMargins(RawFocus, subject);
            Focus = Clamp(RawFocus, bounds);
            return Focus;
        }

        private void StepOnce(Vector2 target, Rect? bounds, float tmod)
        {
            FollowCameraSettings s = Settings;
            Vector2 focus = RawFocus;
            Vector2 v = Velocity;

            // Pull toward the target, per axis, only beyond the dead zone.
            Vector2 to = target - focus;
            float angle = Mathf.Atan2(to.y, to.x);
            float deadX = s.DeadZonePctX * s.ViewWidth;
            float deadY = s.DeadZonePctY * s.ViewHeight;
            float distX = Mathf.Abs(to.x);
            if (distX >= deadX)
                v.x += Mathf.Cos(angle) * Mathf.Max(0f, PULL_FACTOR * distX - deadX) * s.SpeedX * s.TrackingSpeed * tmod;
            float distY = Mathf.Abs(to.y);
            if (distY >= deadY)
                v.y += Mathf.Sin(angle) * Mathf.Max(0f, PULL_FACTOR * distY - deadY) * s.SpeedY * s.TrackingSpeed * tmod;

            // Friction, stronger near the room edge the camera is moving toward.
            float friction = s.BaseFriction - s.TrackingSpeed * s.FrictionPerSpeed * s.BaseFriction;
            float frictionX = friction;
            float frictionY = friction;
            if (bounds.HasValue)
            {
                Rect b = bounds.Value;
                frictionX *= 1f - s.BrakeStrength * BrakeRatio(focus.x, v.x,
                    b.xMin + s.ViewWidth * 0.5f, b.xMax - s.ViewWidth * 0.5f, s.BrakeDistNearBounds * s.ViewWidth);
                frictionY *= 1f - s.BrakeStrength * BrakeRatio(focus.y, v.y,
                    b.yMin + s.ViewHeight * 0.5f, b.yMax - s.ViewHeight * 0.5f, s.BrakeDistNearBounds * s.ViewHeight);
            }

            focus += v * tmod;
            v.x *= Mathf.Pow(Mathf.Clamp01(frictionX), tmod);
            v.y *= Mathf.Pow(Mathf.Clamp01(frictionY), tmod);

            RawFocus = focus;
            Velocity = v;
        }

        /// <summary>0 far from the limit the camera moves toward, 1 at or past it.</summary>
        private static float BrakeRatio(float focus, float velocity, float min, float max, float brakeDist)
        {
            if (brakeDist <= 0f) return 0f;
            float room = velocity <= 0f ? focus - min : max - focus;
            return 1f - Mathf.Clamp01(room / brakeDist);
        }

        private Vector2 KeepInsideMargins(Vector2 focus, Vector2 subject)
        {
            float reachX = Mathf.Max(0f, Settings.ViewWidth * 0.5f - Settings.EdgeMarginSide);
            float reachY = Mathf.Max(0f, Settings.ViewHeight * 0.5f - Settings.EdgeMarginVertical);
            return new Vector2(
                Mathf.Clamp(focus.x, subject.x - reachX, subject.x + reachX),
                Mathf.Clamp(focus.y, subject.y - reachY, subject.y + reachY));
        }

        private Vector2 Clamp(Vector2 focus, Rect? bounds)
        {
            if (!bounds.HasValue) return focus;
            Rect b = bounds.Value;
            float halfW = Settings.ViewWidth * 0.5f;
            float halfH = Settings.ViewHeight * 0.5f;
            return new Vector2(
                b.width < Settings.ViewWidth ? b.center.x : Mathf.Clamp(focus.x, b.xMin + halfW, b.xMax - halfW),
                b.height < Settings.ViewHeight ? b.center.y : Mathf.Clamp(focus.y, b.yMin + halfH, b.yMax - halfH));
        }
    }
}
