using Sightless.Combat;
using Sightless.Core;
using Sightless.Input;
using Sightless.World;
using UnityEngine;

namespace Sightless.Player
{
    /// <summary>
    /// ART-03: feeds <see cref="PlayerMotor"/> state into the Disciple's Animator
    /// (Disciple.controller, built by PlayerAnimatorBuilder) and flips the sprite to the
    /// facing direction. Read-only toward the motor: it never changes movement.
    /// Put the Animator on the same GameObject as the SpriteRenderer.
    /// <para>
    /// ART-14: also picks the combat clip (<see cref="DiscipleAction"/>) from events that already exist: the Strike's phase,
    /// the Parry press and its judgement, a hit, spikes or a pit, Tea, a roll, death. It only listens; gameplay is not
    /// changed. The Animator int <see cref="ACTION"/> is the clip; locomotion plays when it is 0.
    /// </para>
    /// </summary>
    public sealed class PlayerAnimationDriver : MonoBehaviour
    {
        /// <summary>Animator float: |Velocity.x| in u/s.</summary>
        public const string SPEED_X = "SpeedX";
        /// <summary>Animator float: Velocity.y in u/s.</summary>
        public const string VELOCITY_Y = "VelocityY";
        /// <summary>Animator int: 1 rising, 0 apex, -1 falling (see <see cref="AirPhase"/>).</summary>
        public const string AIR_PHASE = "AirPhase";
        /// <summary>Animator bool: standing on ground.</summary>
        public const string GROUNDED = "Grounded";

        /// <summary>Animator int: the <see cref="DiscipleAction"/> playing over locomotion (0 = none).</summary>
        public const string ACTION = "Action";

        private static readonly int ActionId = Animator.StringToHash(ACTION);
        private static readonly int SpeedXId = Animator.StringToHash(SPEED_X);
        private static readonly int VelocityYId = Animator.StringToHash(VELOCITY_Y);
        private static readonly int AirPhaseId = Animator.StringToHash(AIR_PHASE);
        private static readonly int GroundedId = Animator.StringToHash(GROUNDED);

        [Tooltip("Motor to read. Defaults to the PlayerMotor on this object or a parent.")]
        [SerializeField] private PlayerMotor motor;

        [Tooltip("Animator using Disciple.controller. Defaults to one on this object or a child.")]
        [SerializeField] private Animator animator;

        [Tooltip("Renderer flipped to face left. Defaults to the Animator's SpriteRenderer.")]
        [SerializeField] private SpriteRenderer spriteRenderer;

        [Header("Combat clips (ART-14)")]
        [Tooltip("The Strike. Empty: the one on this object, a parent, else the first in the scene.")]
        [OptionalReference]
        [SerializeField] private PlayerStrike strike;

        [Tooltip("Health (Tea, hit, hazards, death). Empty: found like the Strike.")]
        [OptionalReference]
        [SerializeField] private PlayerHealth health;

        [Tooltip("Combat events (Parry judgement, hit taken). Empty: found like the Strike.")]
        [OptionalReference]
        [SerializeField] private CombatDirector combat;

        [Tooltip("Parry press. Empty: found like the Strike.")]
        [OptionalReference]
        [SerializeField] private InputReader input;

        [Tooltip("How long the Parry stance shows after a press (s): its two 0.1 s frames, then the last one holds.")]
        [SerializeField, Min(0.1f)] private float parryStanceSeconds = 0.3f;

        [Tooltip("Standing and drinking, when Health has no Tea lock to read (s).")]
        [SerializeField, Min(0.05f)] private float fallbackHealSeconds = 0.4f;

        private double _hurtUntil = double.NegativeInfinity;
        private double _successUntil = double.NegativeInfinity;
        private double _stanceUntil = double.NegativeInfinity;
        private double _healUntil = double.NegativeInfinity;
        private bool _dead;
        private DiscipleAction _current;
        private DiscipleAction _restart;
        private DiscipleAction _scripted;
        private bool _subscribed;

        private static double Now => Time.timeAsDouble;

        private void Reset() => ResolveReferences();

        private void Awake() => ResolveReferences();

        private void OnEnable() => Subscribe();

        private void OnDisable()
        {
            Unsubscribe();
            ClearScripted();
        }

        private void ResolveReferences()
        {
            if (motor == null) motor = GetComponentInParent<PlayerMotor>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (spriteRenderer == null && animator != null) spriteRenderer = animator.GetComponent<SpriteRenderer>();
            if (strike == null) strike = GetComponentInParent<PlayerStrike>();
            if (health == null) health = GetComponentInParent<PlayerHealth>();
            if (input == null) input = GetComponentInParent<InputReader>();
            if (!Application.isPlaying) return; // scene searches only at run time
            if (strike == null) strike = FindFirstObjectByType<PlayerStrike>();
            if (health == null) health = FindFirstObjectByType<PlayerHealth>();
            if (combat == null) combat = FindFirstObjectByType<CombatDirector>();
            if (input == null) input = FindFirstObjectByType<InputReader>();
        }

        private void Subscribe()
        {
            if (_subscribed) return;
            ResolveReferences();
            _subscribed = true;
            if (strike != null) strike.Started += OnStrikeStarted;
            if (input != null) input.ParryPressed += OnParryPressed;
            if (combat != null)
            {
                combat.Judged += OnJudged;
                combat.PlayerHit += OnPlayerHit;
            }
            if (health != null)
            {
                health.HazardHurt += OnHazardHurt;
                health.Drank += OnDrank;
                health.Died += OnDied;
                health.Respawned += OnRevived;
                health.DreamReset += OnRevived;
            }
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;
            if (strike != null) strike.Started -= OnStrikeStarted;
            if (input != null) input.ParryPressed -= OnParryPressed;
            if (combat != null)
            {
                combat.Judged -= OnJudged;
                combat.PlayerHit -= OnPlayerHit;
            }
            if (health != null)
            {
                health.HazardHurt -= OnHazardHurt;
                health.Drank -= OnDrank;
                health.Died -= OnDied;
                health.Respawned -= OnRevived;
                health.DreamReset -= OnRevived;
            }
        }

        // Events only note what happened; LateUpdate picks the clip by priority, so a hit that kills never shows Hurt.
        private void OnStrikeStarted(StrikeInfo info) => _restart = DiscipleActionSelector.ForStrike(info.Kind, info.ComboIndex);

        private void OnParryPressed(double t)
        {
            if (health != null && health.ControlsLocked) return; // dropped like the judgement itself
            _stanceUntil = Now + parryStanceSeconds;
            _restart = DiscipleAction.ParryStance;
        }

        private void OnJudged(JudgementRecord r)
        {
            if (r.Response != CombatResponse.Parry) return;
            if (r.Result != CombatResult.Perfect && r.Result != CombatResult.Partial) return;
            _successUntil = Now + ClipSeconds(DiscipleAction.ParrySuccess);
            _restart = DiscipleAction.ParrySuccess;
        }

        private void OnPlayerHit(JudgementRecord r, int damage) => StartHurt();
        private void OnHazardHurt(HazardKind kind) => StartHurt();

        private void StartHurt()
        {
            _hurtUntil = Now + ClipSeconds(DiscipleAction.Hurt);
            _restart = DiscipleAction.Hurt;
        }

        private void OnDrank(DrinkOutcome outcome)
        {
            float lockSeconds = health != null && health.Config != null ? health.Config.Tea.LockSeconds : fallbackHealSeconds;
            _healUntil = Now + lockSeconds;
            _restart = DiscipleAction.Heal;
        }

        private void OnDied() => _dead = true;
        private void OnRevived(RespawnPlan plan) => _dead = false;

        private static double ClipSeconds(DiscipleAction a) =>
            DiscipleClipTimings.Total(DiscipleClipTimings.FrameSeconds(a, StrikeFrameData.GddDefault, 0.3, 0.4));

        /// <summary>The clip the Disciple should show now, by the ART-14 priority.</summary>
        public DiscipleAction CurrentAction => _current;

        /// <summary>
        /// A scripted pose for a cutscene (the Prologue): plays <paramref name="action"/> from frame
        /// <paramref name="startFrame"/>, held there when <paramref name="hold"/>, until <see cref="ClearScripted"/>.
        /// While it runs the driver stops choosing clips (facing still follows the motor).
        /// </summary>
        public void PlayScripted(DiscipleAction action, int startFrame = 0, bool hold = false)
        {
            ResolveReferences();
            if (animator == null || action == DiscipleAction.None) return;
            double[] frames = DiscipleClipTimings.FrameSeconds(action, StrikeFrameData.GddDefault, 0.3, 0.4);
            double total = Mathf.Max(0.0001f, (float)DiscipleClipTimings.Total(frames));
            int f = Mathf.Clamp(startFrame, 0, Mathf.Max(0, frames.Length - 1));
            double at = f < frames.Length ? DiscipleClipTimings.FrameStart(frames, f) + frames[f] * 0.5 : 0.0;
            _scripted = action;
            _current = action;
            animator.SetInteger(ActionId, (int)action);
            animator.speed = 1f;
            animator.Play(DiscipleActionSelector.StateName(action), 0, (float)(at / total));
            animator.Update(0f);
            if (hold) animator.speed = 0f;
        }

        /// <summary>Ends <see cref="PlayScripted"/>: normal clip choice resumes.</summary>
        public void ClearScripted()
        {
            if (_scripted == DiscipleAction.None) return;
            _scripted = DiscipleAction.None;
            _current = DiscipleAction.None;
            if (animator != null)
            {
                animator.speed = 1f;
                animator.SetInteger(ActionId, 0);
            }
        }

        private DiscipleAction ChooseAction()
        {
            double now = Now;
            var s = new DiscipleActionInput
            {
                Dead = _dead,
                Hurt = now < _hurtUntil,
                ParrySuccess = now < _successUntil,
                ParryStance = now < _stanceUntil,
                Healing = now < _healUntil,
                Rolling = motor.CurrentAction == MovementAction.Roll,
            };
            StrikeComboModel m = strike != null ? strike.Model : null;
            if (m != null)
            {
                s.StrikePhase = m.Phase;
                s.StrikeKind = m.Current.Kind;
                s.ComboIndex = m.Current.ComboIndex;
            }
            return DiscipleActionSelector.Select(s);
        }

        private void LateUpdate()
        {
            if (animator == null) return;
            if (_scripted != DiscipleAction.None)
            {
                if (spriteRenderer != null && motor != null) spriteRenderer.flipX = motor.FacingDirection < 0;
                return;
            }
            if (motor == null || !motor.enabled || motor.Config == null) return;

            DiscipleAction action = ChooseAction();
            // A restart asked by an event applies only if that clip is the one chosen (a lower-priority one is dropped).
            bool restart = action != DiscipleAction.None && (action != _current || action == _restart);
            _restart = DiscipleAction.None;
            _current = action;
            animator.SetInteger(ActionId, (int)action);
            if (restart) animator.Play(DiscipleActionSelector.StateName(action), 0, 0f);

            Vector2 v = motor.Velocity;
            animator.SetFloat(SpeedXId, AnimationSpeedX(v, motor.ScriptedWalkSpeed));
            animator.SetFloat(VelocityYId, v.y);
            animator.SetInteger(AirPhaseId, AirPhase(v.y, motor.Config.ApexHangSpeedThreshold));
            animator.SetBool(GroundedId, motor.IsGrounded);

            if (spriteRenderer != null) spriteRenderer.flipX = motor.FacingDirection < 0;
        }

        /// <summary>
        /// Horizontal speed shown by the animation: a scripted walk's speed while one moves the frozen Disciple (the motor's
        /// own velocity is 0 then), else |<paramref name="velocity"/>.x|.
        /// </summary>
        public static float AnimationSpeedX(Vector2 velocity, float scriptedWalkSpeed) =>
            scriptedWalkSpeed > 0f ? scriptedWalkSpeed : Mathf.Abs(velocity.x);

        /// <summary>
        /// Air phase from vertical speed: inside ±<paramref name="apexBand"/> (the motor's apex-hang
        /// threshold) is the apex, above it rising, below it falling.
        /// </summary>
        public static int AirPhase(float velocityY, float apexBand)
        {
            if (velocityY > apexBand) return 1;
            if (velocityY < -apexBand) return -1;
            return 0;
        }
    }
}
