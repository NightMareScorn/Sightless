using System;
using System.Collections.Generic;
using Sightless.Core;
using Sightless.Input;
using Sightless.Player;
using UnityEngine;

namespace Sightless.Combat
{
    /// <summary>
    /// The player's Strike as an action (GDD 2.5): runs <see cref="StrikeComboModel"/> on the shared dsp clock,
    /// picks the Counter when a target in reach is staggered, and on the first Active frame strikes every
    /// <see cref="IStrikeTarget"/> in reach in the facing direction (each target applies its own damage windows).
    /// <para>
    /// The judgement of the press against an incoming attack is separate (DEV-28: a Strike answers no attack):
    /// <see cref="PlayerCombatInput"/> sends every press to the resolver.
    /// </para>
    /// Also gives the <see cref="CombatDirector"/> the Counter i-frames (plan Q7) and tells
    /// <see cref="PlayerMotorInputBinder"/> when walking is locked and when a deferred Dodge may start.
    /// </summary>
    [DefaultExecutionOrder(50)] // after input delivery, before CombatDirector (100) expires attacks
    public sealed class PlayerStrike : MonoBehaviour
    {
        [SerializeField] private InputReader input;
        [SerializeField] private CombatDirector combat;
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private StrikeConfig config;
        [Tooltip("Optional: the player's health. While it locks the controls (drinking Tea, dying, returning to SafeGround) a " +
                 "Strike press is dropped (DEV-08).")]
        [OptionalReference]
        [SerializeField] private PlayerHealth health;

        private StrikeComboModel _model;
        private readonly List<IStrikeTarget> _scratch = new List<IStrikeTarget>();
        private Func<bool> _invulnerable;

        /// <summary>A move started.</summary>
        public event Action<StrikeInfo> Started;

        /// <summary>A Strike became Active and reached these targets (possibly none).</summary>
        public event Action<StrikeInfo, int> Swung;

        /// <summary>A deferred Dodge may start now (end of Active).</summary>
        public event Action DodgeReleased;

        /// <summary>The model (valid after Awake).</summary>
        public StrikeComboModel Model => _model;

        /// <summary>True while a Strike started on the ground runs: no walking, no turning, no jump.</summary>
        public bool BlocksGroundMovement => _model != null && _model.BlocksGroundMovement;

        /// <summary>True while a Strike or Counter runs (any phase but Idle).</summary>
        public bool IsBusy => _model != null && _model.Phase != StrikePhase.Idle;

        /// <summary>Drops the running move and any buffered press (death, the move to SafeGround; DEV-08).</summary>
        public void CancelMove() => _model?.Reset();

        /// <summary>True during the whole Counter (GDD 2.5).</summary>
        public bool IsInvulnerable => _model != null && _model.IsInvulnerable;

        /// <summary>The Strike frame data in use (ART-14: the slash picture is sized and timed from it).</summary>
        public StrikeConfig Config => config;

        /// <summary>Now on the combat clock (the time <see cref="StrikeInfo.ActiveTime"/> is on).</summary>
        public double ClockNow => Now;

        private double Now => combat != null && combat.Clock != null ? combat.Clock.Now : 0.0;
        private bool Grounded => motor == null || motor.IsGrounded;
        private bool MotorDodging => motor != null && (motor.IsDodging || motor.DodgePending);
        private int Facing => motor != null ? motor.FacingDirection : 1;
        private Vector2 Feet => transform.position;

        private void Awake()
        {
            if (config == null) Debug.LogError("[PlayerStrike] no StrikeConfig assigned.", this);
            _model = new StrikeComboModel(config != null ? config.ToFrameData() : StrikeFrameData.GddDefault);
            _model.Started += OnStarted;
            _model.ActiveStarted += OnActive;
            _model.DodgeReleased += OnDodgeReleased;
        }

        private void OnEnable()
        {
            if (input != null) input.StrikePressed += OnStrikePressed;
            _invulnerable ??= () => IsInvulnerable;
            if (combat != null) combat.AddInvulnerability(_invulnerable);
        }

        private void OnDisable()
        {
            if (input != null) input.StrikePressed -= OnStrikePressed;
            if (combat != null) combat.RemoveInvulnerability(_invulnerable);
            _model?.Reset();
        }

        private void Update()
        {
            double now = Now;
            // GDD 2.5 (T1): no Strike phase runs while a roll / air-dash is pending or running.
            _model.SetDodging(MotorDodging, now);
            _model.Tick(now, Grounded, AnyCounterable(now));
        }

        /// <summary>
        /// Dodge pressed at <paramref name="t"/>: returns whether the roll may start now (Free, or Startup / Recovery
        /// cancelled) or waits for <see cref="DodgeReleased"/> (<see cref="StrikeDodgeResult.Deferred"/>, pressed in
        /// Active).
        /// </summary>
        public StrikeDodgeResult PressDodge(double t) => _model.PressDodge(t);

        /// <summary>
        /// Walking input <paramref name="moveX"/> this frame (GDD 2.5, DEV-07 V3): at or above the config's threshold it
        /// cancels the Recovery of a ground Strike or Counter (combo back to hit 1, buffered press dropped). Returns true
        /// when it cancelled.
        /// </summary>
        public bool ApplyMoveInput(float moveX)
        {
            float threshold = config != null ? config.MoveCancelThreshold : 0.5f;
            if (_model == null || Mathf.Abs(moveX) < threshold || !_model.CancelRecoveryByMove(Now)) return false;
            Debug.Log("[PlayerStrike] Recovery cancelled by walking (A/D).", this);
            return true;
        }

        private void OnStrikePressed(double t)
        {
            if (combat == null || combat.Clock == null) return;
            if (health != null && health.ControlsLocked) return;
            if (MotorDodging) _model.SetDodging(true, t);
            if (!_model.Press(t, Grounded, AnyCounterable(t)))
                Debug.Log("[PlayerStrike] Strike pressed during a dodge: ignored.", this);
        }

        private bool AnyCounterable(double t)
        {
            if (combat == null || config == null) return false;
            IReadOnlyList<IStrikeTarget> targets = combat.Targets;
            for (int i = 0; i < targets.Count; i++)
            {
                IStrikeTarget target = targets[i];
                if (target.IsAlive && target.CanBeCountered(t)
                    && StrikeReach.Hits(Feet, Facing, config.Reach, config.ReachHeight, target))
                    return true;
            }
            return false;
        }

        private void OnStarted(StrikeInfo s)
        {
            Debug.Log($"[PlayerStrike] {s}", this);
            Started?.Invoke(s);
        }

        private void OnActive(StrikeInfo s)
        {
            if (combat == null || config == null) return;
            // Dead targets (killed earlier this frame, e.g. by the reflected darts) are skipped (V1).
            int landed = StrikeReach.StrikeAll(combat.Targets, _scratch, Feet, Facing, config.Reach, config.ReachHeight, s,
                _model.Data.Combo(0).Damage);
            Swung?.Invoke(s, landed);
        }

        private void OnDodgeReleased(double t) => DodgeReleased?.Invoke();
    }
}
