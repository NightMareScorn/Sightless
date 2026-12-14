using System;
using UnityEngine;

namespace Sightless.Enemies
{
    /// <summary>
    /// The rules of a patrolling enemy (DEV-25 A–C; GDD v2.2 5.6), as plain C#: which state it is in, where it walks this
    /// frame and which way it faces. It never moves up or down (it does not jump, climb or fall); the ground, the walls and
    /// the other enemies come in through <see cref="IEnemyAiTerrain"/> and <see cref="IEnemyAiNeighbours"/>.
    /// <list type="bullet">
    /// <item><b>Patrol</b>: between <see cref="PatrolMinX"/> and <see cref="PatrolMaxX"/> at the patrol speed, pausing at
    /// each end; an edge or a wall before an end turns it round too (with the pause). Equal points: it guards the spot.</item>
    /// <item><b>Sees</b> the player when the player's floor (feet y the last time it stood on ground) is its own floor,
    /// no wall stands between them, and |dx| ≤ the detect range, behind it too. Patrol or Return → Chase.</item>
    /// <item><b>Chase</b>: toward the player at the chase speed until its attack distance less the margin; at an edge or
    /// a wall it stands and waits, facing the player. It may attack while it sees the player.</item>
    /// <item><b>Lost</b>: |dx| beyond the lose range, or not seen (other floor or a wall) for the lose time in a row →
    /// Return: back to the nearest point of its patrol stretch at the patrol speed, then Patrol. It still sees on the
    /// way.</item>
    /// <item><b>Attack</b> while a combo is under way: stands still; afterwards Chase.</item>
    /// <item>Never steps closer than the minimum spacing to another enemy on its floor (no pushing apart).</item>
    /// </list>
    /// </summary>
    /// <example><code>
    /// var ai = new EnemyAiModel(EnemyAiSettings.Default);
    /// ai.Reset(startX: 20f, feetY: 0f, facing: 1);
    /// ai.SetPatrol(20f, 36f);
    /// EnemyAiStep step = ai.Tick(input, terrain, neighbours);
    /// transform.position = new Vector3(step.X, transform.position.y, 0f);
    /// </code></example>
    public sealed class EnemyAiModel
    {
        private const float EPSILON = 1e-4f;

        private int _patrolDir = 1;
        private int _pendingDir;
        private float _pauseLeft;
        private float _unseenFor;
        private float _startX;
        private int _startFacing = 1;

        /// <summary>Creates a model; call <see cref="Reset"/> and <see cref="SetPatrol"/> before the first tick.</summary>
        public EnemyAiModel(EnemyAiSettings settings) => Settings = settings;

        /// <summary>Tuning (may be changed live).</summary>
        public EnemyAiSettings Settings { get; set; }
        /// <summary>Body centre x.</summary>
        public float X { get; private set; }
        /// <summary>Feet y (never changes after <see cref="Reset"/>).</summary>
        public float FeetY { get; private set; }
        /// <summary>1 facing right, −1 left.</summary>
        public int Facing { get; private set; } = 1;
        /// <summary>Current state.</summary>
        public EnemyAiState State { get; private set; } = EnemyAiState.Patrol;
        /// <summary>Left end of the patrol (world x).</summary>
        public float PatrolMinX { get; private set; }
        /// <summary>Right end of the patrol (world x).</summary>
        public float PatrolMaxX { get; private set; }
        /// <summary>True when the two patrol points are the same: it guards one spot.</summary>
        public bool Guards => PatrolMaxX - PatrolMinX <= EPSILON;
        /// <summary>Seconds left of the pause at a patrol end (0 when walking).</summary>
        public float PauseLeft => _pauseLeft;
        /// <summary>Seconds in a row it has not seen the player while chasing.</summary>
        public float UnseenFor => _unseenFor;
        /// <summary>True when it saw the player in the last tick.</summary>
        public bool SeesPlayer { get; private set; }

        /// <summary>Raised on every state change (old, new), for the debug log.</summary>
        public event Action<EnemyAiState, EnemyAiState> StateChanged;

        /// <summary>Back to its start: Patrol at <paramref name="startX"/>, facing <paramref name="facing"/>, no timers.</summary>
        public void Reset(float startX, float feetY, int facing)
        {
            X = _startX = startX;
            FeetY = feetY;
            Facing = _startFacing = facing < 0 ? -1 : 1;
            _patrolDir = Facing;
            _pendingDir = 0;
            _pauseLeft = 0f;
            _unseenFor = 0f;
            SeesPlayer = false;
            SetState(EnemyAiState.Patrol);
        }

        /// <summary>The two patrol points (world x, any order). Equal points: it guards that spot.</summary>
        public void SetPatrol(float a, float b)
        {
            PatrolMinX = Mathf.Min(a, b);
            PatrolMaxX = Mathf.Max(a, b);
        }

        /// <summary>One frame.</summary>
        public EnemyAiStep Tick(in EnemyAiInput input, IEnemyAiTerrain terrain, IEnemyAiNeighbours neighbours)
        {
            EnemyAiSettings s = Settings;
            float dt = Mathf.Max(0f, input.DeltaTime);
            float dx = input.PlayerX - X;
            float distance = Mathf.Abs(dx);
            SeesPlayer = Sees(input, terrain, distance);

            if (input.Attacking)
            {
                SetState(EnemyAiState.Attack);
                return Step(true);
            }
            if (State == EnemyAiState.Attack) SetState(EnemyAiState.Chase); // the combo is over
            if (input.Frozen) return Step(State == EnemyAiState.Chase && SeesPlayer);

            if ((State == EnemyAiState.Patrol || State == EnemyAiState.Return) && SeesPlayer
                && distance <= s.DetectRange + EPSILON)
            {
                _pauseLeft = 0f;
                _pendingDir = 0;
                _unseenFor = 0f;
                SetState(EnemyAiState.Chase);
            }

            switch (State)
            {
                case EnemyAiState.Chase:
                    Chase(input, terrain, neighbours, dt, dx, distance);
                    break;
                case EnemyAiState.Return:
                    WalkBack(terrain, neighbours, dt);
                    break;
                default:
                    Patrol(terrain, neighbours, dt);
                    break;
            }
            return Step(State == EnemyAiState.Chase && SeesPlayer);
        }

        private bool Sees(in EnemyAiInput input, IEnemyAiTerrain terrain, float distance)
        {
            if (!input.HasPlayer) return false;
            if (Mathf.Abs(input.PlayerFloorY - FeetY) > Settings.SameFloorTolerance + EPSILON) return false;
            if (distance > Settings.LoseRange + EPSILON) return false; // too far to matter: no ray
            return terrain == null || terrain.SightClear(X, input.PlayerX, FeetY);
        }

        private void Chase(in EnemyAiInput input, IEnemyAiTerrain terrain, IEnemyAiNeighbours neighbours, float dt,
            float dx, float distance)
        {
            EnemyAiSettings s = Settings;
            _unseenFor = SeesPlayer ? 0f : _unseenFor + dt;
            if (!input.HasPlayer || distance > s.LoseRange + EPSILON || _unseenFor >= s.LoseSightSeconds - EPSILON)
            {
                _unseenFor = 0f;
                SetState(EnemyAiState.Return);
                WalkBack(terrain, neighbours, dt);
                return;
            }

            if (Mathf.Abs(dx) > EPSILON) Facing = dx < 0f ? -1 : 1;
            float stop = Mathf.Max(0f, input.AttackDistance - s.ApproachMargin);
            float want = distance - stop;
            if (want <= EPSILON) return; // in reach: waits for its turn
            TryMove(Facing, Mathf.Min(s.ChaseSpeed * dt, want), terrain, neighbours); // an edge or a wall: waits there
        }

        private void Patrol(IEnemyAiTerrain terrain, IEnemyAiNeighbours neighbours, float dt)
        {
            EnemyAiSettings s = Settings;
            if (Guards)
            {
                if (Mathf.Abs(X - PatrolMinX) > EPSILON)
                {
                    SetState(EnemyAiState.Return); // not on its spot (pushed off by a chase): walk back first
                    WalkBack(terrain, neighbours, dt);
                    return;
                }
                Facing = _startFacing;
                return;
            }

            if (_pauseLeft > 0f)
            {
                _pauseLeft -= dt;
                if (_pauseLeft > 0f) return;
                _pauseLeft = 0f;
                if (_pendingDir != 0) _patrolDir = _pendingDir;
                _pendingDir = 0;
            }

            float target = _patrolDir > 0 ? PatrolMaxX : PatrolMinX;
            float remaining = (target - X) * _patrolDir;
            Facing = _patrolDir;
            if (remaining <= EPSILON || !TryMove(_patrolDir, Mathf.Min(s.PatrolSpeed * dt, remaining), terrain, neighbours))
                TurnAround();
        }

        private void WalkBack(IEnemyAiTerrain terrain, IEnemyAiNeighbours neighbours, float dt)
        {
            float target = Mathf.Clamp(X, PatrolMinX, PatrolMaxX);
            float gap = target - X;
            if (Mathf.Abs(gap) <= EPSILON)
            {
                SetState(EnemyAiState.Patrol);
                return;
            }
            int dir = gap < 0f ? -1 : 1;
            Facing = dir;
            _patrolDir = dir; // carries on the same way once on its stretch
            if (TryMove(dir, Mathf.Min(Settings.PatrolSpeed * dt, Mathf.Abs(gap)), terrain, neighbours)) return;
            if (Guards) return; // its one spot is out of reach for now (another enemy in the way): keeps trying
            // Blocked on the way back (an edge, a wall, another enemy): patrol from here rather than get stuck.
            SetState(EnemyAiState.Patrol);
            TurnAround();
        }

        private void TurnAround()
        {
            _pendingDir = -_patrolDir;
            _pauseLeft = Settings.PatrolPauseSeconds;
            if (_pauseLeft <= 0f)
            {
                _patrolDir = _pendingDir;
                _pendingDir = 0;
            }
        }

        /// <summary>
        /// Moves up to <paramref name="step"/> in <paramref name="dir"/>, shortened to keep the spacing to the enemy ahead.
        /// False (no move) when the spacing leaves nothing or the terrain says no.
        /// </summary>
        private bool TryMove(int dir, float step, IEnemyAiTerrain terrain, IEnemyAiNeighbours neighbours)
        {
            if (step <= EPSILON) return true; // nothing left to walk: not blocked
            float allowed = step;
            if (neighbours != null)
            {
                for (int i = 0; i < neighbours.Count; i++)
                {
                    float ahead = (neighbours.XAt(i) - X) * dir;
                    if (ahead <= 0f) continue; // behind or level: walking away is always allowed
                    allowed = Mathf.Min(allowed, Mathf.Max(0f, ahead - Settings.MinSpacing));
                }
            }
            if (allowed <= EPSILON) return false;
            if (terrain != null && !terrain.CanStep(X, FeetY, dir, allowed)) return false;
            X += dir * allowed;
            return true;
        }

        private EnemyAiStep Step(bool mayAttack) => new EnemyAiStep(X, Facing, State, mayAttack);

        private void SetState(EnemyAiState next)
        {
            if (State == next) return;
            EnemyAiState old = State;
            State = next;
            StateChanged?.Invoke(old, next);
        }
    }
}
