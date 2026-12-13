using System.Collections.Generic;
using Sightless.Combat;
using Sightless.Core;
using UnityEngine;

namespace Sightless.Enemies
{
    /// <summary>
    /// ART-05: draws a <see cref="RhythmEnemy"/> with its sprite clips (Saber / Spear / Dart controller, built by
    /// NpcAnimatorBuilder). Read-only toward combat: the pose comes from <see cref="EnemyAnimationModel"/> on the game clock
    /// (Tell from Tell 1, the hit frame at T, Stagger and Opening windows), so a clip never moves a timing. The Animator runs
    /// at speed 0 and is set to the computed state and frame every LateUpdate (and its <c>State</c> parameter kept equal).
    /// The sprite is drawn facing right and flipped to <see cref="RhythmEnemy.FacingDirection"/>.
    /// <para>
    /// Death: the enemy object is switched off in the same call that kills it, so a separate <see cref="deathBody"/> (not a
    /// child) is placed where it stood, plays the Death clip once, then (<see cref="CorpseFade"/>) fades out over ~2 s and
    /// switches off; enabling the enemy again (reset / respawn) hides it at once.
    /// </para>
    /// Usage: put it beside the enemy; <c>animator</c> and <c>sprite</c> on the body child; clips in <see cref="EnemyAnim"/>
    /// order.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyAnimationDriver : MonoBehaviour
    {
        /// <summary>Animator int parameter: the <see cref="EnemyAnim"/> shown.</summary>
        public const string STATE = "State";
        private static readonly int StateId = Animator.StringToHash(STATE);
        private static readonly string[] STATE_NAMES = System.Enum.GetNames(typeof(EnemyAnim));
        private static int[] _stateHashes;

        [SerializeField] private RhythmEnemy enemy;
        [SerializeField] private Animator animator;
        [SerializeField] private SpriteRenderer sprite;
        [Tooltip("Clips in EnemyAnim order (Idle … Death); their lengths time the one-shot states.")]
        [SerializeField] private AnimationClip[] clips = new AnimationClip[8];
        [Tooltip("Thrown attack (Dart Thrower): the strip releases on frame 0 at Tell 2, frame 1 at T. Off: frame 0 at T.")]
        [SerializeField] private bool releaseAtTell2;
        [Tooltip("Play the Hurt clip after a damaging hit. Off for ordinary enemies (DEV-26 E: it hid the wind-up; they flush " +
                 "red instead); kept for the boss later.")]
        [SerializeField] private bool playsHurtClip;
        [Tooltip("Separate body (Animator with the same controller) left where the enemy died. Optional.")]
        [OptionalReference]
        [SerializeField] private Animator deathBody;
        [Tooltip("Walking (the Prologue entrances) lasts this long (s, game clock) after the last step: the entrance moves in " +
                 "game-clock steps, not every frame. Also how long a loop (Idle, Walk) may be off and keep its phase.")]
        [SerializeField, Min(0f)] private float walkHoldSeconds = 0.15f;
        [Tooltip("A step shorter than this (u) is not walking (float noise, a push).")]
        [SerializeField, Min(0f)] private float walkMinStep = 0.01f;
        [Tooltip("A step longer than this (u) is a teleport (reset, respawn), not walking.")]
        [SerializeField, Min(0f)] private float walkMaxStep = 1f;

        private readonly List<IncomingAttack> _tracked = new List<IncomingAttack>();
        private readonly List<AttackWindow> _windows = new List<AttackWindow>();
        private EnemyClipLengths _lengths;
        private double _hurtAt = double.NegativeInfinity;
        private LocomotionTracker _walk;
        private LoopClock _loops;
        private EnemyAnim _shown = (EnemyAnim)(-1);
        private int _facing = 1;

        private double _shownSince = double.NaN;

        /// <summary>The state shown last frame.</summary>
        public EnemyAnim Shown => _shown;
        /// <summary>Game-clock time of the frame that first showed <see cref="Shown"/>.</summary>
        public double ShownSince => _shownSince;

        private void Awake()
        {
            if (_stateHashes == null)
            {
                _stateHashes = new int[STATE_NAMES.Length];
                for (int i = 0; i < STATE_NAMES.Length; i++) _stateHashes[i] = Animator.StringToHash(STATE_NAMES[i]);
            }
            _lengths = new EnemyClipLengths
            {
                Idle = Length(EnemyAnim.Idle), Walk = Length(EnemyAnim.Walk), Attack = Length(EnemyAnim.Attack),
                Recovery = Length(EnemyAnim.Recovery), Hurt = Length(EnemyAnim.Hurt), Stagger = Length(EnemyAnim.Stagger),
                AttackFrames = Frames(EnemyAnim.Attack),
            };
            if (animator != null) animator.speed = 0f;
            _walk = new LocomotionTracker(walkHoldSeconds, walkMinStep, walkMaxStep);
            _loops = new LoopClock(STATE_NAMES.Length, walkHoldSeconds);
        }

        private void OnEnable()
        {
            if (enemy != null)
            {
                enemy.Struck += OnStruck;
                enemy.Died += OnDied;
            }
            _tracked.Clear();
            _hurtAt = double.NegativeInfinity;
            _shown = (EnemyAnim)(-1);
            _walk.Reset(enemy != null ? enemy.GameTime : 0.0, transform.position.x);
            _loops.Reset();
            if (deathBody != null && deathBody.gameObject.activeSelf) deathBody.gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            if (enemy == null) return;
            enemy.Struck -= OnStruck;
            enemy.Died -= OnDied;
        }

        private void OnStruck(StrikeOutcome outcome)
        {
            _hurtAt = EnemyAnimationModel.HurtStart(playsHurtClip, outcome, enemy.GameTime, _hurtAt);
        }

        private void OnDied(RhythmEnemy who)
        {
            if (deathBody == null) return;
            Transform t = deathBody.transform;
            t.position = transform.position;
            var deathSprite = deathBody.GetComponent<SpriteRenderer>();
            if (deathSprite != null) deathSprite.flipX = _facing < 0;
            deathBody.gameObject.SetActive(true);
            // Full alpha again and the fade restarted, even if the last body was still fading out.
            var fade = deathBody.GetComponent<CorpseFade>();
            if (fade != null) fade.Begin(Time.time);
            deathBody.speed = 1f;
            deathBody.SetInteger(StateId, (int)EnemyAnim.Death);
            deathBody.Play(_stateHashes[(int)EnemyAnim.Death], 0, 0f);
            deathBody.Update(0f);
        }

        private void LateUpdate()
        {
            if (enemy == null || animator == null) return;
            double now = enemy.GameTime;
            // Same clock as the entrance that moves it (PrologueDirector steps it on the game clock).
            bool moving = _walk.Sample(now, transform.position.x);

            TrackAttacks(now);
            AttackWindow? preview = null;
            double previewStart = enemy.Tell1PreviewStart;
            if (!double.IsNaN(previewStart) && enemy.Attack != null)
                preview = new AttackWindow(previewStart, previewStart + enemy.LeadTimeSeconds - AttackLead(), previewStart + enemy.LeadTimeSeconds);

            EnemyVulnerability v = enemy.Vulnerability;
            double staggerStart = v != null ? v.StaggerStart : double.NegativeInfinity;
            double staggerEnd = v != null ? v.StaggerEnd : double.NegativeInfinity;
            double openingEnd = v != null ? v.OpeningEnd : double.NegativeInfinity;

            EnemyPose pose = EnemyAnimationModel.Evaluate(now, _windows, preview, staggerStart, staggerEnd, openingEnd,
                _hurtAt, moving, _loops, _lengths);
            if (pose.State != _shown)
            {
                _shown = pose.State;
                _shownSince = now;
                animator.SetInteger(StateId, (int)pose.State);
            }
            animator.Play(_stateHashes[(int)pose.State], 0, pose.Normalized);
            animator.Update(0f);

            if (pose.State != EnemyAnim.Stagger) _facing = enemy.FacingDirection;
            if (sprite != null) sprite.flipX = _facing < 0;
        }

        /// <summary>Seconds before T at which the attack strip starts.</summary>
        private double AttackLead() => releaseAtTell2 && enemy.Attack != null ? enemy.Attack.Tell2OffsetSeconds : 0.0;

        /// <summary>Keeps every live attack (and judged ones until their strip ends); drops cancelled ones.</summary>
        private void TrackAttacks(double now)
        {
            for (int i = 0; i < enemy.LiveAttackCount; i++)
            {
                IncomingAttack a = enemy.LiveAttackAt(i);
                if (!_tracked.Contains(a)) _tracked.Add(a);
            }
            _windows.Clear();
            double lead = AttackLead();
            for (int i = _tracked.Count - 1; i >= 0; i--)
            {
                IncomingAttack a = _tracked[i];
                var w = new AttackWindow(a.ActiveTime - a.LeadTime, a.ActiveTime - lead, a.ActiveTime);
                bool over = now > EnemyAnimationModel.AttackEnd(w, _lengths) + _lengths.Recovery + 2.0;
                if (a.IsCancelled || over)
                {
                    _tracked.RemoveAt(i);
                    continue;
                }
                _windows.Add(w);
            }
        }

        private double Length(EnemyAnim s)
        {
            int i = (int)s;
            return clips != null && i < clips.Length && clips[i] != null ? clips[i].length : 0.25;
        }

        private int Frames(EnemyAnim s)
        {
            int i = (int)s;
            if (clips == null || i >= clips.Length || clips[i] == null) return 1;
            return Mathf.Max(1, Mathf.RoundToInt(clips[i].length * clips[i].frameRate));
        }
    }
}
