using NUnit.Framework;
using Sightless.CameraRig;
using UnityEngine;

namespace Sightless.Tests.CameraRig
{
    /// <summary>
    /// GD-07 / GDD 2.10: the Dead Cells-style follow camera. Reference values (deepnight gameBase
    /// Camera.hx) on a 20 × 11.25 u view: dead zone 4% × 10% (0.8 u, 1.125 u), pull 0.015 / 0.023 per
    /// frame, friction 0.89 × (1 − 0.027) = 0.86597 per frame.
    /// </summary>
    public class FollowCameraModelTests
    {
        private const float DT = 1f / 60f;
        private const float DEAD_X = 0.8f;
        private const float DEAD_Y = 1.125f;
        private const float FRICTION = 0.89f * (1f - 0.027f);
        private const float RUN_SPEED = 9f;
        private const float MAX_FALL_SPEED = 20f;

        private FollowCameraModel _camera;

        [SetUp]
        public void SetUp()
        {
            _camera = new FollowCameraModel(FollowCameraSettings.Reference);
            _camera.SnapTo(Vector2.zero, null);
        }

        private void Hold(Vector2 target, int steps, Rect? bounds = null)
        {
            for (int i = 0; i < steps; i++) _camera.Step(target, target, bounds, DT);
        }

        [Test]
        public void TargetInsideDeadZone_CameraDoesNotMove()
        {
            Hold(new Vector2(DEAD_X - 0.05f, DEAD_Y - 0.05f), 120);

            Assert.AreEqual(Vector2.zero, _camera.RawFocus);
        }

        [Test]
        public void TargetBeyondDeadZone_FirstFrameIsASmallPull_NotAJump()
        {
            // (0.8 × 4 − 0.8) × 0.015 = 0.036 u in the first frame, toward the target.
            _camera.Step(new Vector2(4f, 0f), new Vector2(4f, 0f), null, DT);

            Assert.AreEqual(0.036f, _camera.RawFocus.x, 1e-4f);
            Assert.AreEqual(0f, _camera.RawFocus.y, 1e-6f);
        }

        [Test]
        public void VerticalPull_IsStrongerThanHorizontal()
        {
            // Same distance beyond the dead zone on each axis (2 u), so only the pull differs:
            // 0.8 × 2 × 0.015 = 0.024 u sideways, 0.8 × 2 × 0.023 = 0.0368 u down.
            var sideways = new Vector2(DEAD_X / 0.8f + 2f, 0f);
            var below = new Vector2(0f, -(DEAD_Y / 0.8f + 2f));
            var other = new FollowCameraModel(FollowCameraSettings.Reference);
            other.SnapTo(Vector2.zero, null);

            _camera.Step(sideways, sideways, null, DT);
            other.Step(below, below, null, DT);

            Assert.AreEqual(0.024f, _camera.RawFocus.x, 1e-4f);
            Assert.AreEqual(-0.0368f, other.RawFocus.y, 1e-4f);
        }

        [Test]
        public void TargetBeyondDeadZone_CameraSettlesWithinRestDistance()
        {
            var target = new Vector2(5f, -4f);

            Hold(target, 600);

            Vector2 lag = target - _camera.RawFocus;
            Assert.LessOrEqual(Mathf.Abs(lag.x), _camera.RestDistance.x + 1e-3f);
            Assert.LessOrEqual(Mathf.Abs(lag.y), _camera.RestDistance.y + 1e-3f);
            Assert.Less(_camera.Velocity.magnitude, 1e-3f);
        }

        [Test]
        public void NoVerticalDeadZone_CameraRecentresFully()
        {
            // GameCamera uses this while the Disciple stands: after dropping 1.3 u onto a platform
            // (inside the airborne dead zone) the camera still settles on the new ground.
            FollowCameraSettings standing = FollowCameraSettings.Reference;
            standing.DeadZonePctY = 0f;
            _camera.Settings = standing;
            var target = new Vector2(0f, -1.3f);

            Hold(target, 120);

            Assert.AreEqual(target.y, _camera.RawFocus.y, 0.01f);
        }

        [Test]
        public void RunningTarget_LagConvergesToTheReferenceValue()
        {
            // Steady state: (0.8 L − 0.8) × 0.015 = D (1 − friction), D = 9 / 60 u per frame → L = 2.675 u
            // before the move, L − D = 2.525 u after it.
            float perFrame = RUN_SPEED * DT;
            float expected = (perFrame * (1f - FRICTION) / 0.015f + DEAD_X) / 0.8f - perFrame;
            Vector2 target = Vector2.zero;

            for (int i = 0; i < 600; i++)
            {
                target.x += perFrame;
                _camera.Step(target, target, null, DT);
            }

            Assert.AreEqual(expected, target.x - _camera.RawFocus.x, 0.02f);
            Assert.AreEqual(2.525f, expected, 0.01f);
        }

        [TestCase(30f)]
        [TestCase(144f)]
        public void OtherFrameRates_EndCloseToSixtyHertz(float fps)
        {
            float RunFor(float rate)
            {
                var c = new FollowCameraModel(FollowCameraSettings.Reference);
                c.SnapTo(Vector2.zero, null);
                Vector2 target = Vector2.zero;
                int steps = Mathf.RoundToInt(2f * rate);
                for (int i = 0; i < steps; i++)
                {
                    target.x += RUN_SPEED / rate;
                    c.Step(target, target, null, 1f / rate);
                }
                return c.RawFocus.x;
            }

            Assert.AreEqual(RunFor(60f), RunFor(fps), 0.25f);
        }

        [Test]
        public void LongFrame_IsSplitIntoSixtyHertzSteps()
        {
            var target = new Vector2(4f, 0f); // inside the 5 u side margin, so only the spring acts
            var hitch = new FollowCameraModel(FollowCameraSettings.Reference);
            hitch.SnapTo(Vector2.zero, null);

            Hold(target, 30);
            hitch.Step(target, target, null, 0.5f);

            Assert.AreEqual(_camera.RawFocus.x, hitch.RawFocus.x, 1e-3f);
        }

        [Test]
        public void RoomBounds_ViewNeverLeavesTheRoom()
        {
            var room = new Rect(0f, 0f, 40f, 20f);
            var corner = new Vector2(1f, 1f);
            _camera.SnapTo(new Vector2(20f, 10f), room);

            Hold(corner, 600, room);

            Assert.AreEqual(10f, _camera.Focus.x, 1e-4f, "half the view width from the left wall");
            Assert.AreEqual(5.625f, _camera.Focus.y, 1e-4f, "half the view height from the floor");
        }

        [Test]
        public void RoomNarrowerThanView_IsCentredOnThatAxis()
        {
            var room = new Rect(0f, 0f, 12f, 30f);

            _camera.SnapTo(new Vector2(2f, 20f), room);
            Hold(new Vector2(11f, 20f), 120, room);

            Assert.AreEqual(6f, _camera.Focus.x, 1e-4f);
            Assert.AreEqual(20f, _camera.Focus.y, 1e-4f);
        }

        [Test]
        public void NearRoomEdge_CameraBrakes()
        {
            // Room edge at x = 40 → the focus may reach 30; braking starts 2 u before, at 28.
            var room = new Rect(0f, 0f, 40f, 20f);
            var start = new Vector2(29f, 10f);
            var target = new Vector2(36f, 10f);
            var free = new FollowCameraModel(FollowCameraSettings.Reference);
            free.SnapTo(start, null);
            _camera.SnapTo(start, room);

            for (int i = 0; i < 5; i++)
            {
                free.Step(target, target, null, DT);
                _camera.Step(target, target, room, DT);
            }

            Assert.Less(_camera.Velocity.x, free.Velocity.x * 0.5f);
        }

        [Test]
        public void TerminalFall_SubjectStaysInsideTheBottomMargin()
        {
            // Without the margin the spring would trail 4.8 u behind the feet at 20 u/s.
            const float REACH = 11.25f * 0.5f - 2f;
            Vector2 feet = Vector2.zero;
            var offset = new Vector2(0f, 1f);
            _camera.SnapTo(feet + offset, null);

            for (int i = 0; i < 240; i++)
            {
                feet.y -= MAX_FALL_SPEED * DT;
                _camera.Step(feet + offset, feet, null, DT);
                Assert.LessOrEqual(_camera.Focus.y - feet.y, REACH + 1e-3f);
            }
        }

        [Test]
        public void SnapTo_PutsTheFocusOnTheTarget_WithNoVelocity()
        {
            Hold(new Vector2(8f, 3f), 20);

            _camera.SnapTo(new Vector2(-30f, 7f), null);

            Assert.AreEqual(new Vector2(-30f, 7f), _camera.Focus);
            Assert.AreEqual(Vector2.zero, _camera.Velocity);
        }
    }
}
