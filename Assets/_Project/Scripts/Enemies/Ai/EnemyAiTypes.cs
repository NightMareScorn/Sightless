namespace Sightless.Enemies
{
    /// <summary>What a patrolling enemy is doing (DEV-25 A; GDD v2.2 5.6).</summary>
    public enum EnemyAiState
    {
        /// <summary>Walks between its two patrol points (or guards one spot).</summary>
        Patrol = 0,
        /// <summary>Saw the player: walks up to its attack reach and waits there for its turn.</summary>
        Chase = 1,
        /// <summary>A combo is planned or under way: stands still.</summary>
        Attack = 2,
        /// <summary>Lost the player: walks back to its patrol stretch.</summary>
        Return = 3,
    }

    /// <summary>
    /// The ground around an enemy, as <see cref="EnemyAiModel"/> sees it (DEV-25). The game asks Physics2D
    /// (<c>Physics2DEnemyTerrain</c>); tests use a fake. x values are body centres, y values feet.
    /// </summary>
    public interface IEnemyAiTerrain
    {
        /// <summary>
        /// True when a body at <paramref name="x"/> standing at <paramref name="feetY"/> may move <paramref name="dx"/>
        /// (≥ 0) in <paramref name="direction"/> (±1): there is still ground under its leading foot there (it never walks
        /// off an edge) and no wall in the way.
        /// </summary>
        bool CanStep(float x, float feetY, int direction, float dx);

        /// <summary>True when no wall stands between <paramref name="fromX"/> and <paramref name="toX"/> at body height above <paramref name="feetY"/>.</summary>
        bool SightClear(float fromX, float toX, float feetY);
    }

    /// <summary>The other enemies on the same floor, as x of their body centres (DEV-25: they keep 1 u apart).</summary>
    public interface IEnemyAiNeighbours
    {
        /// <summary>How many.</summary>
        int Count { get; }

        /// <summary>Body centre x of the <paramref name="index"/>-th.</summary>
        float XAt(int index);
    }

    /// <summary>What <see cref="EnemyAiModel.Tick"/> needs about one frame.</summary>
    public struct EnemyAiInput
    {
        /// <summary>False when there is no player (nothing to see).</summary>
        public bool HasPlayer;
        /// <summary>The player's body centre x.</summary>
        public float PlayerX;
        /// <summary>The player's feet y the last time it stood on ground (a jump does not change its floor).</summary>
        public float PlayerFloorY;
        /// <summary>Centre-to-centre distance at which the attack lands: reach + both half bodies (u).</summary>
        public float AttackDistance;
        /// <summary>A combo is planned or under way, up to the end of its Recovery: stands still, state Attack.</summary>
        public bool Attacking;
        /// <summary>Stands still and keeps its state (held, Stagger, Opening, the player dying or just respawned).</summary>
        public bool Frozen;
        /// <summary>Seconds since the last frame.</summary>
        public float DeltaTime;
    }

    /// <summary>What one frame of <see cref="EnemyAiModel"/> decided.</summary>
    public readonly struct EnemyAiStep
    {
        /// <summary>Body centre x after the frame.</summary>
        public readonly float X;
        /// <summary>Way the body faces (1 right, −1 left).</summary>
        public readonly int Facing;
        /// <summary>State after the frame.</summary>
        public readonly EnemyAiState State;
        /// <summary>True when the enemy may start an attack (it sees the player and is after it).</summary>
        public readonly bool MayAttack;

        /// <summary>Creates a step.</summary>
        public EnemyAiStep(float x, int facing, EnemyAiState state, bool mayAttack)
        {
            X = x;
            Facing = facing;
            State = state;
            MayAttack = mayAttack;
        }
    }

    /// <summary>Tuning of <see cref="EnemyAiModel"/> (from <c>EnemyAiConfig</c>). Distances in u, speeds in u/s.</summary>
    public struct EnemyAiSettings
    {
        /// <summary>Patrol and walk-back speed. DEV-25: 1.5.</summary>
        public float PatrolSpeed;
        /// <summary>Pause at each end of the patrol (and at an edge or a wall). DEV-25: 0.6 s.</summary>
        public float PatrolPauseSeconds;
        /// <summary>Speed toward the player. DEV-25: 3.5.</summary>
        public float ChaseSpeed;
        /// <summary>Sees the player within this |dx| (same floor, no wall). DEV-25: 8.</summary>
        public float DetectRange;
        /// <summary>Gives up beyond this |dx|. DEV-25: 14.</summary>
        public float LoseRange;
        /// <summary>Same floor: |player floor y − feet y| ≤ this. DEV-25 Q1: 1.0.</summary>
        public float SameFloorTolerance;
        /// <summary>Gives up after not seeing the player (other floor, or a wall) this long in a row. DEV-25 Q2: 3 s.</summary>
        public float LoseSightSeconds;
        /// <summary>Never walks closer than this to another enemy on its floor (x). DEV-25: 1.</summary>
        public float MinSpacing;
        /// <summary>Stops this far inside its attack distance. DEV-25 Q9: 0.3.</summary>
        public float ApproachMargin;

        /// <summary>The DEV-25 values.</summary>
        public static EnemyAiSettings Default => new EnemyAiSettings
        {
            PatrolSpeed = 1.5f,
            PatrolPauseSeconds = 0.6f,
            ChaseSpeed = 3.5f,
            DetectRange = 8f,
            LoseRange = 14f,
            SameFloorTolerance = 1f,
            LoseSightSeconds = 3f,
            MinSpacing = 1f,
            ApproachMargin = 0.3f,
        };
    }
}
