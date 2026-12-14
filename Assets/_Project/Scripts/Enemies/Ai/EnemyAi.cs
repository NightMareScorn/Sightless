using System.Collections.Generic;
using Sightless.Combat;
using Sightless.Player;
using UnityEngine;

namespace Sightless.Enemies
{
    /// <summary>
    /// Patrol, detect, chase (DEV-25; GDD v2.2 5.6) for a Saber Bandit or a Spearman: put it beside the enemy. The rules
    /// are <see cref="EnemyAiModel"/>; this component feeds it the frame (the player, the ground through
    /// <see cref="Physics2DEnemyTerrain"/>, the other enemies on its floor from <see cref="CombatDirector.Targets"/>) and
    /// moves the transform along x. Without it an enemy stands where it is put (the Prologue, the Combat Sandbox, the Dart
    /// Thrower).
    /// <list type="bullet">
    /// <item>Runs before <see cref="RhythmEnemy"/> each frame, so the reach test sees where it now stands.</item>
    /// <item>It is the enemy's <see cref="IEnemyAttackGate"/>: no attack while patrolling, walking back, or with the
    /// player out of sight.</item>
    /// <item>Stands still while held, staggered, open, attacking (from the combo being planned to
    /// <see cref="EnemyAiConfig.AttackRecoverySeconds"/> after its last T), and while the player is dying, being moved
    /// back to SafeGround, or in the hold after a respawn.</item>
    /// <item>Starts over (Patrol, where it stands) when enabled and when the enemy is reset
    /// (<see cref="RhythmEnemy.WasReset"/>).</item>
    /// </list>
    /// Movement and the AI's own timers use <c>Time.deltaTime</c> (smooth; DEV-25 Q5); every combat time is on the game
    /// clock.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    [DisallowMultipleComponent]
    public sealed class EnemyAi : MonoBehaviour, IEnemyAttackGate
    {
        [SerializeField] private RhythmEnemy enemy;
        [Tooltip("Shared AI tuning (Data/Enemies/EnemyAiConfig.asset).")]
        [SerializeField] private EnemyAiConfig config;
        [Tooltip("Left patrol point (world x of the body centre). Equal points: it guards the spot it starts on.")]
        [SerializeField] private float patrolMinX;
        [Tooltip("Right patrol point (world x of the body centre).")]
        [SerializeField] private float patrolMaxX;
        [Tooltip("Faces this way when it starts (1 right, −1 left); a guard keeps facing it.")]
        [SerializeField] private int startFacing = -1;
        [Tooltip("Log every state change to the console (debug).")]
        [SerializeField] private bool logStates = true;

        /// <summary>Two enemies stand on the same floor when their feet are this close (u).</summary>
        private const float SAME_FLOOR_FEET = 0.5f;

        private readonly Neighbours _neighbours = new Neighbours();
        private EnemyAiModel _model;
        private Physics2DEnemyTerrain _terrain;
        private PlayerMotor _motor;
        private PlayerHealth _health;
        private Transform _player;
        private float _playerFloorY;
        private bool _playerFloorKnown;
        private bool _mayAttack;

        /// <summary>The model (valid after Awake).</summary>
        public EnemyAiModel Model => _model;
        /// <summary>The enemy it drives.</summary>
        public RhythmEnemy Enemy => enemy;
        /// <summary>Config in use.</summary>
        public EnemyAiConfig Config => config;
        /// <summary>Left patrol point.</summary>
        public float PatrolMinX => patrolMinX;
        /// <summary>Right patrol point.</summary>
        public float PatrolMaxX => patrolMaxX;
        /// <summary>Current state (Patrol before Awake).</summary>
        public EnemyAiState State => _model != null ? _model.State : EnemyAiState.Patrol;

        /// <inheritdoc />
        public bool MayStartAttack => !isActiveAndEnabled || _mayAttack;

        /// <summary>The state as the debug readout writes it (DEV-25 H).</summary>
        public static string Label(EnemyAiState state)
        {
            switch (state)
            {
                case EnemyAiState.Chase: return "Áp sát";
                case EnemyAiState.Attack: return "Ra đòn";
                case EnemyAiState.Return: return "Mất dấu";
                default: return "Tuần tra";
            }
        }

        private void Awake()
        {
            if (enemy == null) enemy = GetComponent<RhythmEnemy>();
            _model = new EnemyAiModel(config != null ? config.Settings : EnemyAiSettings.Default);
            _model.StateChanged += OnStateChanged;
            _terrain = new Physics2DEnemyTerrain(config, enemy != null ? enemy.BodyHalfWidth : 0.4f,
                enemy != null ? enemy.BodyHeight : 1.8f);
            StartOver();
        }

        private void OnDestroy()
        {
            if (_model != null) _model.StateChanged -= OnStateChanged;
        }

        private void OnEnable()
        {
            if (enemy != null) enemy.WasReset += OnEnemyReset;
            StartOver();
        }

        private void OnDisable()
        {
            if (enemy != null)
            {
                enemy.WasReset -= OnEnemyReset;
                enemy.FacingOverride = 0;
            }
            _mayAttack = false;
        }

        private void OnEnemyReset(RhythmEnemy _) => StartOver();

        /// <summary>Patrol from where it stands now, timers cleared (enable, reset).</summary>
        public void StartOver()
        {
            if (_model == null) return;
            Vector3 p = transform.position;
            _model.Reset(p.x, p.y, startFacing);
            _model.SetPatrol(patrolMinX, patrolMaxX);
            _mayAttack = false;
            _playerFloorKnown = false;
            if (enemy != null) enemy.FacingOverride = _model.Facing;
        }

        private void Update() => Step(Time.deltaTime);

        /// <summary>One frame of <paramref name="deltaTime"/> seconds (Update; tests call it directly).</summary>
        public void Step(float deltaTime)
        {
            if (enemy == null || _model == null) return;
            CombatDirector combat = enemy.Director;
            if (combat != null && config != null) _model.Settings = config.Settings; // live tuning
            FindPlayer(combat);
            TrackPlayerFloor();

            double now = enemy.GameTime;
            var input = new EnemyAiInput
            {
                HasPlayer = _player != null && _player.gameObject.activeInHierarchy,
                PlayerX = enemy.PlayerCenter.x,
                PlayerFloorY = _playerFloorKnown ? _playerFloorY : _player != null ? _player.position.y : 0f,
                AttackDistance = (enemy.Attack != null ? enemy.Attack.ReachUnits : 0f) + enemy.BodyHalfWidth
                                 + enemy.PlayerHalfWidth,
                Attacking = IsAttacking(combat, now),
                Frozen = IsFrozen(combat, now),
                DeltaTime = deltaTime,
            };
            GatherNeighbours(combat);

            EnemyAiStep step = _model.Tick(input, _terrain, _neighbours);
            Vector3 p = transform.position;
            if (!Mathf.Approximately(p.x, step.X)) transform.position = new Vector3(step.X, p.y, p.z);
            enemy.FacingOverride = step.State == EnemyAiState.Attack ? 0 : step.Facing;
            _mayAttack = step.MayAttack;
        }

        /// <summary>A combo planned or under way, up to its Recovery after the last T (game clock).</summary>
        private bool IsAttacking(CombatDirector combat, double now)
        {
            if (enemy.LiveAttackCount > 0) return true;
            AttackTokenScheduler turns = combat != null ? combat.AttackTurns : null;
            if (turns != null && turns.IsHolding(enemy, now)) return true;
            float recovery = config != null ? config.AttackRecoverySeconds : 0.5f;
            return now < enemy.LastPlannedActiveTime + recovery;
        }

        /// <summary>Held, dead, staggered or open, or the player is not playing (dying, SafeGround, the respawn hold).</summary>
        private bool IsFrozen(CombatDirector combat, double now)
        {
            if (enemy.IsHeld || !enemy.IsAlive) return true;
            EnemyVulnerability v = enemy.Vulnerability;
            if (v == null || v.StateAt(now) != VulnerabilityState.Normal) return true;
            if (_health != null && !_health.IsPlaying) return true;
            return combat != null && now < combat.CombosHeldUntil;
        }

        private void FindPlayer(CombatDirector combat)
        {
            Transform p = combat != null ? combat.Player : null;
            if (p == _player) return;
            _player = p;
            _motor = p != null ? p.GetComponent<PlayerMotor>() : null;
            _health = p != null ? p.GetComponent<PlayerHealth>() : null;
            _playerFloorKnown = false;
        }

        /// <summary>The player's floor: its feet y the last time it stood on ground (DEV-25 Q1: a jump keeps it).</summary>
        private void TrackPlayerFloor()
        {
            if (_player == null) return;
            bool grounded = _motor == null || !_motor.isActiveAndEnabled || _motor.IsGrounded;
            if (!grounded && _playerFloorKnown) return;
            _playerFloorY = _player.position.y;
            _playerFloorKnown = true;
        }

        private void GatherNeighbours(CombatDirector combat)
        {
            _neighbours.Xs.Clear();
            if (combat == null) return;
            IReadOnlyList<IStrikeTarget> targets = combat.Targets;
            float feetY = transform.position.y;
            for (int i = 0; i < targets.Count; i++)
            {
                if (!(targets[i] is RhythmEnemy other) || ReferenceEquals(other, enemy) || !other.IsAlive) continue;
                Vector3 o = other.transform.position;
                if (Mathf.Abs(o.y - feetY) <= SAME_FLOOR_FEET) _neighbours.Xs.Add(o.x);
            }
        }

        private void OnStateChanged(EnemyAiState from, EnemyAiState to)
        {
            if (logStates) Debug.Log($"[EnemyAi] {name}: {Label(from)} → {Label(to)}.", this);
        }

        private sealed class Neighbours : IEnemyAiNeighbours
        {
            public readonly List<float> Xs = new List<float>(8);
            public int Count => Xs.Count;
            public float XAt(int index) => Xs[index];
        }

#if UNITY_EDITOR
        /// <summary>Debug (Editor only, DEV-25 H): the patrol stretch, the 8 u / 14 u lines and the state.</summary>
        private void OnDrawGizmos()
        {
            Vector3 p = transform.position;
            float h = enemy != null ? enemy.BodyHeight : 1.8f;
            Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.9f);
            Gizmos.DrawLine(new Vector3(patrolMinX, p.y + 0.05f), new Vector3(patrolMaxX, p.y + 0.05f));
            Gizmos.DrawLine(new Vector3(patrolMinX, p.y), new Vector3(patrolMinX, p.y + 0.4f));
            Gizmos.DrawLine(new Vector3(patrolMaxX, p.y), new Vector3(patrolMaxX, p.y + 0.4f));
            float detect = config != null ? config.DetectRange : 8f;
            float lose = config != null ? config.LoseRange : 14f;
            Gizmos.color = new Color(1f, 0.85f, 0.3f, 0.6f);
            Gizmos.DrawLine(new Vector3(p.x - detect, p.y + h * 0.5f), new Vector3(p.x + detect, p.y + h * 0.5f));
            Gizmos.color = new Color(1f, 0.4f, 0.3f, 0.4f);
            Gizmos.DrawLine(new Vector3(p.x - lose, p.y + h * 0.5f + 0.1f), new Vector3(p.x + lose, p.y + h * 0.5f + 0.1f));
            UnityEditor.Handles.Label(new Vector3(p.x - 0.5f, p.y + h + 0.9f), Label(State));
        }
#endif
    }
}
