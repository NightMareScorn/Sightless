using System.Collections.Generic;
using NUnit.Framework;
using Sightless.EditorTools.Prologue;
using Sightless.Player;
using Sightless.Tests.Player;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.Prologue
{
    /// <summary>
    /// LD-01 plan Q22: the committed map (prologue_map.txt) played with the real movement (PlayerMovementModel +
    /// KinematicMover2D + PlayerMovementConfig.asset) in a box world built from the map, at 60 Hz. Each jump is tried at
    /// several take-off points, second-jump and dash timings, running right the whole time: the cart (2 u) and the step to
    /// roof A (3 u) take a single jump; roof A → roof B (+4 u over a 5 u gap) cannot be reached with a single jump, dash or
    /// not, and can with a double jump; roof C (4 u) and the beam (5 u) need the double jump; every step down after roof B
    /// drops at most 3 u.
    /// </summary>
    public class PrologueGeometryTests
    {
        private const string CONFIG = "Assets/_Project/Data/Config/PlayerMovementConfig.asset";
        private const float DT = 1f / 60f;
        private const float SECONDS = 3f;
        private static readonly Vector2 SIZE = new Vector2(0.6f, 1.6f); // Player.prefab's box
        private static readonly float[] SECOND_DELAYS = { 0.1f, 0.2f, 0.3f, 0.4f, 0.5f, 0.6f };
        private static readonly float[] DASH_DELAYS = { 0.05f, 0.15f, 0.25f, 0.35f, 0.45f, 0.55f };
        private const float MAX_STEP_DOWN = 3f;

        private PrologueMap _map;
        private FakeBoxWorld _world;
        private PlayerMovementConfig _config;

        [SetUp]
        public void SetUp()
        {
            _map = PrologueMap.Load();
            _config = AssetDatabase.LoadAssetAtPath<PlayerMovementConfig>(CONFIG);
            Assert.IsNotNull(_config, CONFIG);
            _world = new FakeBoxWorld();
            for (int y = _map.MinY; y <= _map.MaxY; y++)
            {
                foreach (Vector2Int r in _map.Runs(_map.Ground, y)) _world.Add(r.x, y, r.y, y + 1);
                foreach (Vector2Int r in _map.Runs(_map.OneWay, y)) _world.AddOneWay(r.x, y, r.y, y + 1);
            }
        }

        /// <summary>One try: run right from <paramref name="start"/>, jump at <paramref name="jumpAtX"/>, maybe jump again or dash.</summary>
        private bool Lands(Vector2 start, float jumpAtX, float secondDelay, float dashDelay, float feetY, float xMin, float xMax)
        {
            var model = new PlayerMovementModel(_config);
            var mover = new KinematicMover2D(_world, SIZE, _config);
            model.ResetState(true);
            Vector2 center = start + new Vector2(0f, SIZE.y * 0.5f + 0.01f);
            int jumpFrame = -1;
            for (int frame = 0; frame * DT < SECONDS; frame++)
            {
                float feetX = center.x;
                var input = new MovementInput { MoveX = 1f, JumpHeld = jumpFrame >= 0 };
                if (jumpFrame < 0 && model.IsGrounded && feetX >= jumpAtX)
                {
                    input.JumpPressed = input.JumpHeld = true;
                    jumpFrame = frame;
                }
                else if (jumpFrame >= 0)
                {
                    float since = (frame - jumpFrame) * DT;
                    if (!float.IsNaN(secondDelay) && Mathf.Abs(since - secondDelay) < DT * 0.5f) input.JumpPressed = true;
                    if (!float.IsNaN(dashDelay) && Mathf.Abs(since - dashDelay) < DT * 0.5f) input.DodgePressed = true;
                }

                Vector2 delta = model.Tick(input, DT);
                MoveResult result = mover.Move(center, delta, airborne: !model.IsGrounded,
                    includeOneWay: !model.IsDroppingThrough);
                model.ApplyCollisions(result);
                center = result.Position;

                float feet = center.y - SIZE.y * 0.5f;
                if (jumpFrame >= 0 && model.IsGrounded && Mathf.Abs(feet - feetY) < 0.05f && center.x >= xMin && center.x <= xMax)
                    return true;
            }
            return false;
        }

        private IEnumerable<(float jumpAt, float second, float dash)> Tries(float[] jumpAt, bool doubleJump, bool dash)
        {
            foreach (float j in jumpAt)
            {
                if (!doubleJump && !dash) yield return (j, float.NaN, float.NaN);
                if (doubleJump) foreach (float s in SECOND_DELAYS) yield return (j, s, float.NaN);
                if (dash) foreach (float d in DASH_DELAYS) yield return (j, float.NaN, d);
            }
        }

        private int Successes(Vector2 start, float[] jumpAt, bool doubleJump, bool dash, float feetY, float xMin, float xMax)
        {
            int n = 0;
            foreach (var t in Tries(jumpAt, doubleJump, dash))
                if (Lands(start, t.jumpAt, t.second, t.dash, feetY, xMin, xMax)) n++;
            return n;
        }

        [Test]
        public void Map_HasTheApprovedHeights()
        {
            Assert.AreEqual(3, _map.GroundTop(18), "cart 2 u");
            Assert.AreEqual(6, _map.GroundTop(25), "roof A feet y 6");
            Assert.AreEqual(10, _map.GroundTop(40), "roof B feet y 10");
            Assert.AreEqual(5, _map.GroundTop(102), "roof C 4 u");
            Assert.AreEqual(172, _map.EndX, "172 u wide (arena B removed)");
        }

        [Test]
        public void Cart_SingleJumpFromTheYard()
        {
            Assert.Greater(Successes(new Vector2(13f, 1f), new[] { 14.5f, 15f, 15.5f, 16f }, false, false, 3f, 17f, 21f), 0);
        }

        [Test]
        public void CartToRoofA_SingleJump()
        {
            Assert.Greater(Successes(new Vector2(17.5f, 3f), new[] { 18.5f, 19f, 19.5f, 20f }, false, false, 6f, 21f, 31f), 0);
        }

        private static readonly float[] ROOF_A_TAKEOFF = { 28.5f, 29f, 29.5f, 30f, 30.4f, 30.65f };

        [Test]
        public void RoofAToRoofB_SingleJump_FailsWithOrWithoutDash()
        {
            var start = new Vector2(27.5f, 6f);

            Assert.AreEqual(0, Successes(start, ROOF_A_TAKEOFF, false, false, 10f, 36f, 47f), "single");
            Assert.AreEqual(0, Successes(start, ROOF_A_TAKEOFF, false, true, 10f, 36f, 47f), "single + dash");
        }

        [Test]
        public void RoofAToRoofB_DoubleJump_Reaches()
        {
            Assert.Greater(Successes(new Vector2(27.5f, 6f), ROOF_A_TAKEOFF, true, false, 10f, 36f, 47f), 0);
        }

        private static readonly float[] YARD_TAKEOFF_C = { 93f, 94f, 95f, 96f, 97f };

        [Test]
        public void RoofC_NeedsTheDoubleJump()
        {
            var start = new Vector2(91f, 1f);

            Assert.AreEqual(0, Successes(start, YARD_TAKEOFF_C, false, true, 5f, 98f, 106f), "single (+ dash)");
            Assert.AreEqual(0, Successes(start, YARD_TAKEOFF_C, false, false, 5f, 98f, 106f), "single");
            Assert.Greater(Successes(start, YARD_TAKEOFF_C, true, false, 5f, 98f, 106f), 0, "double");
        }

        private static readonly float[] HALL_TAKEOFF = { 138f, 139f, 140f, 142f };

        [Test]
        public void Beam_NeedsTheDoubleJump()
        {
            var start = new Vector2(137f, 1f);

            Assert.AreEqual(0, Successes(start, HALL_TAKEOFF, false, false, 6f, 138f, 154f), "single");
            Assert.AreEqual(0, Successes(start, HALL_TAKEOFF, false, true, 6f, 138f, 154f), "single + dash");
            Assert.Greater(Successes(start, HALL_TAKEOFF, true, false, 6f, 138f, 154f), 0, "double");
        }

        [Test]
        public void StepsDownAfterRoofB_AtMostThreeUnitsEach()
        {
            for (int x = 36; x < 58; x++)
            {
                float drop = _map.GroundTop(x) - _map.GroundTop(x + 1);
                Assert.LessOrEqual(drop, MAX_STEP_DOWN, $"x {x} → {x + 1}");
            }
        }
    }
}
