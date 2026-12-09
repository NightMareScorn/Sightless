using System;
using System.Collections.Generic;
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
    /// The judgement of the press against an incoming attack (Strike answers Darts) is separate and unchanged:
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

        private StrikeComboModel _model;
        private readonly List<IStrikeTarget> _scratch = new List<IStrikeTarget>();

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

        /// <summary>True during the whole Counter (GDD 2.5).</summary>
        public bool IsInvulnerable => _model != null && _model.IsInvulnerable;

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
            if (combat != null) combat.PlayerInvulnerable = () => IsInvulnerable;
        }

        private void OnDisable()
        {
            if (input != null) input.StrikePressed -= OnStrikePressed;
            if (combat != null) combat.PlayerInvulnerable = null;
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

        private void OnStrikePressed(double t)
        {
            if (combat == null || combat.Clock == null) return;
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

            // Copy first: a target that dies leaves the list while we iterate.
            _scratch.Clear();
            IReadOnlyList<IStrikeTarget> targets = combat.Targets;
            for (int i = 0; i < targets.Count; i++)
                if (targets[i].IsAlive && StrikeReach.Hits(Feet, Facing, config.Reach, config.ReachHeight, targets[i]))
                    _scratch.Add(targets[i]);

            int ordinary = _model.Data.Combo(0).Damage;
            foreach (IStrikeTarget target in _scratch)
                target.ReceiveStrike(s.Kind, s.Move.Damage, ordinary, s.ActiveTime);
            Swung?.Invoke(s, _scratch.Count);
        }

        private void OnDodgeReleased(double t) => DodgeReleased?.Invoke();
    }
}
