using System.Collections.Generic;
using NUnit.Framework;
using Sightless.CameraRig;
using UnityEngine;

namespace Sightless.Tests.CameraRig
{
    /// <summary>GD-07 / GDD 2.10: framing numbers derived from the default CameraConfig.</summary>
    public class CameraFramingMathTests
    {
        private const float VIEW_W = 20f;
        private const float VIEW_H = 11.25f;
        private const float EPS = 1e-4f;

        private static CameraFraming Default() =>
            CameraFramingMath.Compute(VIEW_W, VIEW_H, feetBelowCenter: 1f, deadZoneWidth: 1f, deadZoneHeight: 4f,
                sideMargin: 5f, verticalMargin: 2f, lookaheadMax: 2.5f);

        [Test]
        public void FeetOneUnitBelowCentre_IsPositiveScreenY()
        {
            Assert.AreEqual(1f / VIEW_H, Default().ScreenPosition.y, EPS); // Cinemachine y runs down
            Assert.AreEqual(0f, Default().ScreenPosition.x, EPS);
        }

        [Test]
        public void DeadZone_OneByFourUnits()
        {
            Assert.AreEqual(1f / VIEW_W, Default().DeadZoneSize.x, EPS);
            Assert.AreEqual(4f / VIEW_H, Default().DeadZoneSize.y, EPS);
        }

        [Test]
        public void HardLimitWidth_KeepsDiscipleFiveUnitsFromSides_IncludingLookahead()
        {
            // Tracked point within ±2.5 u of centre; the Disciple is at most 2.5 u behind it → ≥ 5 u from edges.
            Assert.AreEqual(5f / VIEW_W, Default().HardLimitSize.x, EPS);
        }

        [Test]
        public void HardLimitHeight_KeepsTwoUnitsFromTopAndBottom()
        {
            Assert.AreEqual((VIEW_H - 4f) / VIEW_H, Default().HardLimitSize.y, EPS);
        }

        [Test]
        public void HardLimitOffset_RecentresTheLimitsOnTheScreen()
        {
            CameraFraming f = Default();
            // Cinemachine: shift = offset × 0.5 × (hard − dead); must cancel the screen position.
            float shift = f.HardLimitOffset.y * 0.5f * (f.HardLimitSize.y - f.DeadZoneSize.y);
            Assert.AreEqual(-f.ScreenPosition.y, shift, EPS);
        }

        [Test]
        public void HardLimits_NeverSmallerThanDeadZone()
        {
            CameraFraming f = CameraFramingMath.Compute(VIEW_W, VIEW_H, 0f, 12f, 4f, 5f, 2f, 2.5f);
            Assert.GreaterOrEqual(f.HardLimitSize.x, f.DeadZoneSize.x);
        }

        [Test]
        public void ConfigDefaults_MatchGdd()
        {
            var c = ScriptableObject.CreateInstance<CameraConfig>();
            try
            {
                CameraFraming fromConfig = CameraFramingMath.Compute(c);
                CameraFraming expected = Default();
                Assert.AreEqual(expected.ScreenPosition, fromConfig.ScreenPosition);
                Assert.AreEqual(expected.DeadZoneSize, fromConfig.DeadZoneSize);
                Assert.AreEqual(expected.HardLimitSize, fromConfig.HardLimitSize);
                Assert.AreEqual(new Vector2(0.15f, 0.35f), c.Damping);
            }
            finally
            {
                Object.DestroyImmediate(c);
            }
        }
    }

    /// <summary>GDD 2.10: look-ahead by velocity, horizontal only, capped, ~0.3 s to settle.</summary>
    public class VelocityLookaheadTests
    {
        private const float TIME = 0.22f;
        private const float MAX = 2.5f;
        private const float SETTLE = 0.3f;
        private const float DT = 1f / 60f;
        private const float RUN = 9f;
        private const float ROLL = 13.3f;

        private static VelocityLookahead Make() => new VelocityLookahead(TIME, MAX, SETTLE);

        private static float Run(VelocityLookahead l, float vx, float seconds)
        {
            int steps = Mathf.RoundToInt(seconds / DT);
            for (int i = 0; i < steps; i++) l.Step(vx, DT);
            return l.Offset;
        }

        [Test]
        public void Running_TargetsAboutTwoUnits()
        {
            Assert.AreEqual(1.98f, Make().TargetFor(RUN), 1e-4f);
        }

        [Test]
        public void Rolling_IsCappedAtMax()
        {
            Assert.AreEqual(MAX, Make().TargetFor(ROLL), 1e-4f);
            Assert.AreEqual(-MAX, Make().TargetFor(-ROLL), 1e-4f);
        }

        [Test]
        public void StandingStill_NoOffset_EvenAfterTurning()
        {
            // Facing changes without velocity (turning to Parry) never move the camera.
            Assert.AreEqual(0f, Run(Make(), 0f, 1f), 1e-6f);
        }

        [Test]
        public void AfterSettleTime_ReachesNinetyFivePercent()
        {
            float offset = Run(Make(), RUN, SETTLE);
            Assert.AreEqual(1.98f * 0.95f, offset, 0.02f);
        }

        [Test]
        public void BeforeSettle_NotYetThere()
        {
            Assert.Less(Run(Make(), RUN, 0.1f), 1.98f * 0.7f);
        }

        [Test]
        public void Stopping_ReturnsToCentre()
        {
            VelocityLookahead l = Make();
            Run(l, RUN, 1f);
            Assert.AreEqual(0f, Run(l, 0f, 1f), 0.01f);
        }

        [Test]
        public void Reset_SnapsToZero()
        {
            VelocityLookahead l = Make();
            Run(l, RUN, 1f);
            l.Reset();
            Assert.AreEqual(0f, l.Offset);
        }
    }

    /// <summary>GDD 2.10: whole pixels, linear decay, replace not add, capped, scaled by the setting.</summary>
    public class ScreenShakeModelTests
    {
        private const float DT = 1f / 60f;
        private static readonly ShakePreset HIT = new ShakePreset(2, 0.15f);
        private static readonly ShakePreset HEAVY = new ShakePreset(3, 0.2f);
        private static readonly ShakePreset LANDING = new ShakePreset(1, 0.1f, verticalOnly: true);

        [Test]
        public void Hit_StartsAtTwoPixels()
        {
            var m = new ScreenShakeModel();
            m.Start(HIT);
            Vector2Int o = m.Step(DT);
            Assert.AreEqual(2, Mathf.Abs(o.x));
            Assert.AreEqual(2, Mathf.Abs(o.y));
        }

        [Test]
        public void Hit_EndsAfterDuration()
        {
            var m = new ScreenShakeModel();
            m.Start(HIT);
            for (int i = 0; i < 9; i++) m.Step(DT); // 0.15 s: amplitude has decayed to 0 px
            Assert.AreEqual(Vector2Int.zero, m.Step(DT));
            m.Step(DT);
            Assert.IsFalse(m.IsShaking);
        }

        [Test]
        public void Amplitude_DecaysLinearly_InWholePixels()
        {
            var m = new ScreenShakeModel();
            m.Start(HEAVY);
            var seen = new List<int>();
            while (m.IsShaking) { seen.Add(m.CurrentAmplitudePixels()); m.Step(DT); }
            for (int i = 1; i < seen.Count; i++) Assert.LessOrEqual(seen[i], seen[i - 1]);
            Assert.AreEqual(3, seen[0]);
        }

        [Test]
        public void NewShake_ReplacesInsteadOfAdding()
        {
            var m = new ScreenShakeModel();
            m.Start(HEAVY);
            m.Start(HIT);
            Assert.AreEqual(2, m.CurrentAmplitudePixels());
        }

        [Test]
        public void Cap_LimitsEveryAxis()
        {
            var m = new ScreenShakeModel { MaxPixels = 3 };
            m.Start(new ShakePreset(8, 0.2f));
            Vector2Int o = m.Step(DT);
            Assert.LessOrEqual(Mathf.Abs(o.x), 3);
            Assert.LessOrEqual(Mathf.Abs(o.y), 3);
        }

        [Test]
        public void IntensityZero_NoShake()
        {
            var m = new ScreenShakeModel { Intensity = 0f };
            m.Start(HEAVY);
            Assert.AreEqual(Vector2Int.zero, m.Step(DT));
        }

        [Test]
        public void IntensityHalf_HalvesAmplitude()
        {
            var m = new ScreenShakeModel { Intensity = 0.5f };
            m.Start(new ShakePreset(2, 0.2f));
            Assert.AreEqual(1, m.CurrentAmplitudePixels());
        }

        [Test]
        public void HardLanding_ShakesOnlyVertically()
        {
            var m = new ScreenShakeModel();
            m.Start(LANDING);
            Vector2Int o = m.Step(DT);
            Assert.AreEqual(0, o.x);
            Assert.AreEqual(1, Mathf.Abs(o.y));
        }
    }

    /// <summary>GDD 2.10: the camera belongs to the room that contains the Disciple.</summary>
    public class CameraRoomSelectorTests
    {
        private static readonly Rect ROOM_A = Rect.MinMaxRect(-2f, -4f, 49f, 16f);
        private static readonly Rect ROOM_B = Rect.MinMaxRect(49f, -6f, 95f, 16f);
        private static readonly List<Rect> ROOMS = new List<Rect> { ROOM_A, ROOM_B };

        [Test]
        public void PointInRoomB_SelectsB()
        {
            Assert.AreEqual(1, CameraRoomSelector.Select(ROOMS, 0, new Vector2(60f, 0f)));
        }

        [Test]
        public void WhileStillInsideCurrentRoom_KeepsIt_EvenWhereRoomsOverlap()
        {
            var overlapping = new List<Rect> { Rect.MinMaxRect(0f, 0f, 10f, 10f), Rect.MinMaxRect(8f, 0f, 20f, 10f) };
            Assert.AreEqual(0, CameraRoomSelector.Select(overlapping, 0, new Vector2(9f, 1f)));
            Assert.AreEqual(1, CameraRoomSelector.Select(overlapping, 1, new Vector2(9f, 1f)));
        }

        [Test]
        public void PointOutsideEveryRoom_KeepsCurrentRoom()
        {
            Assert.AreEqual(1, CameraRoomSelector.Select(ROOMS, 1, new Vector2(200f, 0f)));
        }

        [Test]
        public void NoCurrentRoom_PicksTheContainingOne()
        {
            Assert.AreEqual(0, CameraRoomSelector.Select(ROOMS, -1, new Vector2(3f, 0f)));
        }
    }
}
