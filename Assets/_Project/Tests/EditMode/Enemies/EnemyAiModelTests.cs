using System.Collections.Generic;
using NUnit.Framework;
using Sightless.Enemies;
using UnityEngine;

namespace Sightless.Tests.Enemies
{
    /// <summary>
    /// DEV-25 A–C: <see cref="EnemyAiModel"/> on a fake level (floors as x stretches at a feet y, walls as x lines), frame
    /// by frame at 60 fps.
    /// </summary>
    public class EnemyAiModelTests
    {
        private const float DT = 1f / 60f;
        private const float HALF = 0.4f;
        private const float SABER_DISTANCE = 2.7f; // reach 2 + 0.4 + 0.3
        private const float EPS = 1e-3f;

        private FakeTerrain _terrain;
        private FakeNeighbours _neighbours;
        private EnemyAiModel _ai;
        private EnemyAiInput _input;

        [SetUp]
        public void SetUp()
        {
            _terrain = new FakeTerrain();
            _terrain.Floors.Add(new Floor(0f, 0f, 60f)); // one long floor, feet y 0
            _neighbours = new FakeNeighbours();
            _ai = new EnemyAiModel(EnemyAiSettings.Default);
            _ai.Reset(20f, 0f, 1);
            _ai.SetPatrol(20f, 30f);
            _input = new EnemyAiInput { HasPlayer = false, AttackDistance = SABER_DISTANCE, DeltaTime = DT };
        }

        // ---------- patrol ----------

        [Test]
        public void Patrol_WalksToTheOtherPoint_At1Point5UnitsPerSecond_Facing_TheWay_It_Walks()
        {
            Run(2f);

            Assert.AreEqual(23f, _ai.X, 0.05f);
            Assert.AreEqual(1, _ai.Facing);
            Assert.AreEqual(EnemyAiState.Patrol, _ai.State);
        }

        [Test]
        public void Patrol_PausesAtEachEnd_ThenWalksBack()
        {
            // Arrange: 10 u at 1.5 u/s = 6.67 s to the right end.
            Run(6.7f);
            Assert.AreEqual(30f, _ai.X, EPS, "at the right end");

            // Act: within the 0.6 s pause it stays; after it, it walks left.
            Run(0.5f);
            float during = _ai.X;
            Run(0.6f);

            // Assert
            Assert.AreEqual(30f, during, EPS, "pauses");
            Assert.Less(_ai.X, 30f - 0.2f, "walks back");
            Assert.AreEqual(-1, _ai.Facing);
        }

        [Test]
        public void Patrol_GoesBackAndForth_BetweenExactlyItsTwoPoints()
        {
            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i < 30 / DT; i++)
            {
                Tick();
                min = Mathf.Min(min, _ai.X);
                max = Mathf.Max(max, _ai.X);
            }

            Assert.AreEqual(20f, min, EPS);
            Assert.AreEqual(30f, max, EPS);
        }

        [Test]
        public void Patrol_EdgeBeforeItsPoint_TurnsAroundWithoutFalling()
        {
            // Arrange: the floor ends at 28 but the patrol goes to 34.
            _terrain.Floors.Clear();
            _terrain.Floors.Add(new Floor(0f, 0f, 28f));
            _ai.SetPatrol(20f, 34f);

            // Act
            float max = float.MinValue;
            for (int i = 0; i < 12 / DT; i++)
            {
                Tick();
                max = Mathf.Max(max, _ai.X);
            }

            // Assert: the leading foot never left the floor, and it came back.
            Assert.LessOrEqual(max + HALF, 28f + EPS);
            Assert.Greater(max, 27f, "walked up to the edge");
            Assert.Less(_ai.X, max - 1f, "turned round");
        }

        [Test]
        public void Patrol_WallBeforeItsPoint_TurnsAround()
        {
            _terrain.Walls.Add(26f);

            float max = float.MinValue;
            for (int i = 0; i < 9 / DT; i++)
            {
                Tick();
                max = Mathf.Max(max, _ai.X);
            }

            Assert.LessOrEqual(max + HALF, 26f + EPS);
            Assert.Less(_ai.X, max - 1f, "turned round");
        }

        [Test]
        public void Patrol_EqualPoints_GuardsTheSpot()
        {
            _ai.SetPatrol(20f, 20f);

            Run(5f);

            Assert.AreEqual(20f, _ai.X, EPS);
            Assert.AreEqual(1, _ai.Facing);
            Assert.AreEqual(EnemyAiState.Patrol, _ai.State);
        }

        // ---------- detect ----------

        [Test]
        public void Detect_Within8UnitsBehindItsBack_TurnsAndChases()
        {
            // Arrange: walking right, the player 7 u to its left.
            Player(13f, 0f);

            // Act
            EnemyAiStep step = Tick();

            // Assert
            Assert.AreEqual(EnemyAiState.Chase, step.State);
            Assert.AreEqual(-1, step.Facing);
            Assert.IsTrue(step.MayAttack);
        }

        [Test]
        public void Detect_Beyond8Units_KeepsPatrolling()
        {
            Player(11.5f, 0f);

            Assert.AreEqual(EnemyAiState.Patrol, Tick().State);
        }

        [Test]
        public void Detect_PlayerOnTheFloorAbove_7UnitsUp_IsNotSeen()
        {
            Player(22f, 7f); // R9

            EnemyAiStep step = Tick();

            Assert.AreEqual(EnemyAiState.Patrol, step.State);
            Assert.IsFalse(step.MayAttack);
        }

        [Test]
        public void Detect_PlayerWithinTheSameFloorTolerance_IsSeen()
        {
            Player(24f, 1f);

            Assert.AreEqual(EnemyAiState.Chase, Tick().State);
        }

        [Test]
        public void Detect_ThroughAWall_IsNotSeen()
        {
            _terrain.Walls.Add(23f);
            Player(25f, 0f);

            Assert.AreEqual(EnemyAiState.Patrol, Tick().State);
        }

        // ---------- chase ----------

        [Test]
        public void Chase_WalksAt3Point5UnitsPerSecond_StopsAtItsAttackDistanceLessTheMargin()
        {
            // Arrange
            Player(27f, 0f);

            // Act: 0.5 s at 3.5 u/s = 1.75 u.
            Run(0.5f);
            float half = _ai.X;
            Run(3f);

            // Assert
            Assert.AreEqual(21.75f, half, 0.06f);
            Assert.AreEqual(27f - (SABER_DISTANCE - 0.3f), _ai.X, EPS);
            Assert.AreEqual(1, _ai.Facing);
            Assert.AreEqual(EnemyAiState.Chase, _ai.State);
        }

        [Test]
        public void Chase_PlayerAcrossAPit_WaitsAtTheEdge_FacingThePlayer()
        {
            // Arrange: floor to 28, a pit, the player at 31 on the far side (same height).
            _terrain.Floors.Clear();
            _terrain.Floors.Add(new Floor(0f, 0f, 28f));
            _terrain.Floors.Add(new Floor(0f, 30f, 60f));
            _ai.Reset(24f, 0f, 1);
            Player(31.5f, 0f);

            // Act
            Run(5f);

            // Assert
            Assert.AreEqual(28f - HALF, _ai.X, 0.07f, "leading foot at the edge");
            Assert.LessOrEqual(_ai.X + HALF, 28f + EPS, "never over the pit");
            Assert.AreEqual(1, _ai.Facing);
            Assert.AreEqual(EnemyAiState.Chase, _ai.State);
        }

        [Test]
        public void Chase_PlayerWalksAway_ItFollows()
        {
            Player(24f, 0f);
            Run(2f);

            Player(30f, 0f);
            Run(3f);

            Assert.AreEqual(30f - 2.4f, _ai.X, EPS);
        }

        [Test]
        public void Chase_TwoEnemies_NeverStepCloserThan1Unit()
        {
            // Arrange: another enemy waits 1.5 u ahead, between this one and the player.
            _neighbours.Xs.Add(25f);
            Player(28f, 0f);

            // Act
            Run(3f);

            // Assert
            Assert.AreEqual(24f, _ai.X, EPS);
        }

        [Test]
        public void Patrol_AnotherEnemyAhead_TurnsAroundBeforeIt()
        {
            _neighbours.Xs.Add(25f);

            float max = float.MinValue;
            for (int i = 0; i < 8 / DT; i++)
            {
                Tick();
                max = Mathf.Max(max, _ai.X);
            }

            Assert.AreEqual(24f, max, 0.03f);
            Assert.Less(_ai.X, 23f);
        }

        // ---------- lose ----------

        [Test]
        public void Lose_PlayerBeyond14Units_WalksBackToItsPatrol()
        {
            // Arrange: chasing a player who runs off left.
            _ai.SetPatrol(30f, 40f);
            _ai.Reset(30f, 0f, 1);
            Player(25f, 0f);
            Run(1f);
            Assert.AreEqual(EnemyAiState.Chase, _ai.State);

            // Act
            Player(_ai.X - 14.5f, 0f);
            EnemyAiStep step = Tick();

            // Assert
            Assert.AreEqual(EnemyAiState.Return, step.State);
            Assert.AreEqual(1, step.Facing, "back toward its stretch");
            Assert.IsFalse(step.MayAttack);
        }

        [Test]
        public void Lose_OnAnotherFloor_After3SecondsInARow_NotBefore()
        {
            // Arrange
            Player(25f, 0f);
            Run(0.5f);
            Player(25f, 7f);

            // Act / Assert
            Run(2.9f);
            Assert.AreEqual(EnemyAiState.Chase, _ai.State, "2.9 s");
            Run(0.15f);
            Assert.AreNotEqual(EnemyAiState.Chase, _ai.State, "3 s: lost (back on its stretch at once)");
        }

        [Test]
        public void Lose_SeenAgainWithin3Seconds_TheCountStartsOver()
        {
            Player(25f, 0f);
            Run(0.5f);
            Player(25f, 7f);
            Run(2f);
            Player(25f, 0f);
            Run(0.1f);
            Player(25f, 7f);

            Run(2.5f);

            Assert.AreEqual(EnemyAiState.Chase, _ai.State);
        }

        [Test]
        public void Lose_BehindAWall_For3Seconds()
        {
            // Arrange: chasing; then a wall stands between them (Q2: same count as another floor).
            Player(25f, 0f);
            Run(0.2f);
            _terrain.Walls.Add(_ai.X + 1f);

            Run(3.1f);

            Assert.AreNotEqual(EnemyAiState.Chase, _ai.State);
        }

        [Test]
        public void Return_WalksBackAt1Point5_ThenPatrolsAgain_AndStillSees()
        {
            // Arrange: lost the player 6 u left of its stretch.
            _ai.SetPatrol(30f, 40f);
            _ai.Reset(24f, 0f, 1);
            Player(20f, 0f);
            Run(0.5f);
            Player(20f, 7f);
            Run(3.1f);
            Assert.AreEqual(EnemyAiState.Return, _ai.State);
            float from = _ai.X;

            // Act
            Run(1f);
            float after1 = _ai.X;
            _input.HasPlayer = false;
            Run(5f);

            // Assert
            Assert.AreEqual(from + 1.5f, after1, 0.05f);
            Assert.AreEqual(EnemyAiState.Patrol, _ai.State);
            Assert.GreaterOrEqual(_ai.X, 30f - EPS);
        }

        [Test]
        public void Return_PlayerComesWithin8Units_ChasesAgain()
        {
            _ai.SetPatrol(30f, 40f);
            _ai.Reset(24f, 0f, 1);
            Player(20f, 0f);
            Run(0.5f);
            Player(20f, 7f);
            Run(3.1f);
            Assert.AreEqual(EnemyAiState.Return, _ai.State);

            Player(_ai.X + 5f, 0f);
            Tick();

            Assert.AreEqual(EnemyAiState.Chase, _ai.State);
        }

        // ---------- standing still ----------

        [Test]
        public void Attacking_StandsStill_StateAttack_ThenChasesAgain()
        {
            Player(27f, 0f);
            Run(0.2f);
            float x = _ai.X;

            _input.Attacking = true;
            Run(1f);
            Assert.AreEqual(x, _ai.X, EPS, "still during the combo");
            Assert.AreEqual(EnemyAiState.Attack, _ai.State);

            _input.Attacking = false;
            Tick();
            Assert.AreEqual(EnemyAiState.Chase, _ai.State);
            Assert.Greater(_ai.X, x);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Frozen_StandsStill_AndKeepsItsState(bool chasing)
        {
            if (chasing) Player(27f, 0f);
            Run(0.2f);
            EnemyAiState state = _ai.State;
            float x = _ai.X;

            _input.Frozen = true; // held, Stagger, Opening, the player dying
            Run(2f);

            Assert.AreEqual(x, _ai.X, EPS);
            Assert.AreEqual(state, _ai.State);
        }

        [Test]
        public void Reset_BackToPatrolAtTheStart()
        {
            Player(27f, 0f);
            Run(1f);

            _ai.Reset(20f, 0f, 1);

            Assert.AreEqual(EnemyAiState.Patrol, _ai.State);
            Assert.AreEqual(20f, _ai.X, EPS);
            Assert.AreEqual(0f, _ai.UnseenFor, EPS);
        }

        [Test]
        public void StateChanged_IsRaisedOnEveryChange()
        {
            var changes = new List<(EnemyAiState, EnemyAiState)>();
            _ai.StateChanged += (a, b) => changes.Add((a, b));
            Player(24f, 0f);

            Tick();

            CollectionAssert.AreEqual(new[] { (EnemyAiState.Patrol, EnemyAiState.Chase) }, changes);
        }

        // ---------- harness ----------

        private void Player(float x, float floorY)
        {
            _input.HasPlayer = true;
            _input.PlayerX = x;
            _input.PlayerFloorY = floorY;
        }

        private EnemyAiStep Tick() => _ai.Tick(_input, _terrain, _neighbours);

        private void Run(float seconds)
        {
            int frames = Mathf.RoundToInt(seconds / DT);
            for (int i = 0; i < frames; i++) Tick();
        }

        private readonly struct Floor
        {
            public readonly float FeetY, MinX, MaxX;
            public Floor(float feetY, float minX, float maxX)
            {
                FeetY = feetY;
                MinX = minX;
                MaxX = maxX;
            }
        }

        /// <summary>Floors as x stretches; walls as vertical lines blocking every floor.</summary>
        private sealed class FakeTerrain : IEnemyAiTerrain
        {
            public readonly List<Floor> Floors = new List<Floor>();
            public readonly List<float> Walls = new List<float>();

            public bool CanStep(float x, float feetY, int direction, float dx)
            {
                float to = x + direction * dx;
                float foot = to + direction * HALF;
                bool ground = false;
                foreach (Floor f in Floors)
                    if (Mathf.Abs(f.FeetY - feetY) < 0.01f && foot >= f.MinX - 1e-4f && foot <= f.MaxX + 1e-4f) ground = true;
                if (!ground) return false;
                foreach (float w in Walls)
                    if ((w - x) * direction > 0f && (w - foot) * direction < -1e-4f) return false;
                return true;
            }

            public bool SightClear(float fromX, float toX, float feetY)
            {
                foreach (float w in Walls)
                    if (w > Mathf.Min(fromX, toX) && w < Mathf.Max(fromX, toX)) return false;
                return true;
            }
        }

        private sealed class FakeNeighbours : IEnemyAiNeighbours
        {
            public readonly List<float> Xs = new List<float>();
            public int Count => Xs.Count;
            public float XAt(int index) => Xs[index];
        }
    }
}
