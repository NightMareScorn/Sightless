using System.Collections.Generic;
using Sightless.Combat;
using Sightless.Core;
using UnityEngine;

namespace Sightless.Enemies
{
    /// <summary>
    /// Draws the <see cref="Gatekeeper"/> with its sprite clips (ART-09 controller, DEV-15). Read-only toward combat: the pose is
    /// <see cref="GatekeeperAnimationModel"/> on the game clock, so a clip never moves a timing. The Animator runs at speed 0 and
    /// is set to the computed state and frame every LateUpdate. Drawn facing right and flipped to the boss's facing. Its death is
    /// drawn by a separate body (the boss object is switched off when it dies), like the other enemies.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GatekeeperAnimationDriver : MonoBehaviour
    {
        private static readonly int StateId = Animator.StringToHash(EnemyAnimationDriver.STATE);
        private static readonly string[] STATE_NAMES = System.Enum.GetNames(typeof(GatekeeperAnim));
        private static int[] _stateHashes;

        [SerializeField] private Gatekeeper boss;
        [SerializeField] private Animator animator;
        [SerializeField] private SpriteRenderer sprite;
        [Tooltip("Clips in GatekeeperAnim order (Idle … Death).")]
        [SerializeField] private AnimationClip[] clips = new AnimationClip[11];
        [Tooltip("Separate body (Animator with the same controller) left where the boss died.")]
        [OptionalReference]
        [SerializeField] private Animator deathBody;
        [Tooltip("A loop (Idle, Walk) may be off this long (s) and keep its phase.")]
        [SerializeField, Min(0f)] private float loopHoldSeconds = 0.15f;
        [Tooltip("The last frame of a strip is held this long after it (s).")]
        [SerializeField, Min(0f)] private float holdSeconds = 0.25f;
        [Tooltip("The blade in the floor (first frame of the Heavy) shows this long from T, also before the Stagger of a Perfect Dodge (s).")]
        [SerializeField, Min(0f)] private float heavyImpactSeconds = 0.3f;

        private readonly List<IncomingAttack> _tracked = new List<IncomingAttack>();
        private readonly Dictionary<IncomingAttack, GatekeeperHit> _kinds = new Dictionary<IncomingAttack, GatekeeperHit>();
        private readonly List<GatekeeperAttackWindow> _windows = new List<GatekeeperAttackWindow>();
        private GatekeeperClipLengths _lengths;
        private LoopClock _loops;
        private GatekeeperAnim _shown = (GatekeeperAnim)(-1);
        private int _facing = -1;

        /// <summary>The state shown last frame.</summary>
        public GatekeeperAnim Shown => _shown;

        private void Awake()
        {
            if (_stateHashes == null)
            {
                _stateHashes = new int[STATE_NAMES.Length];
                for (int i = 0; i < STATE_NAMES.Length; i++) _stateHashes[i] = Animator.StringToHash(STATE_NAMES[i]);
            }
            _lengths = new GatekeeperClipLengths
            {
                Idle = Length(GatekeeperAnim.Idle), Walk = Length(GatekeeperAnim.Walk), Backstep = Length(GatekeeperAnim.Backstep),
                Block = Length(GatekeeperAnim.Block), Slash = Length(GatekeeperAnim.Slash), Thrust = Length(GatekeeperAnim.Thrust),
                Heavy = Length(GatekeeperAnim.Heavy), Darts = Length(GatekeeperAnim.Darts), Stagger = Length(GatekeeperAnim.Stagger),
                DartsFrames = Frames(GatekeeperAnim.Darts), Hold = holdSeconds,
                HeavyImpact = heavyImpactSeconds,
            };
            if (animator != null) animator.speed = 0f;
            _loops = new LoopClock(STATE_NAMES.Length, loopHoldSeconds);
        }

        private void OnEnable()
        {
            if (boss != null) boss.Died += OnDied;
            _tracked.Clear();
            _kinds.Clear();
            _shown = (GatekeeperAnim)(-1);
            _loops.Reset();
            if (deathBody != null && deathBody.gameObject.activeSelf) deathBody.gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            if (boss != null) boss.Died -= OnDied;
        }

        private void OnDied(RhythmEnemy who)
        {
            if (deathBody == null) return;
            deathBody.transform.position = transform.position;
            var deathSprite = deathBody.GetComponent<SpriteRenderer>();
            if (deathSprite != null) deathSprite.flipX = _facing < 0;
            deathBody.gameObject.SetActive(true);
            deathBody.speed = 1f; // the death plays by itself and holds its last frame
            deathBody.SetInteger(StateId, (int)GatekeeperAnim.Death);
            deathBody.Play(_stateHashes[(int)GatekeeperAnim.Death], 0, 0f);
            deathBody.Update(0f);
        }

        private void LateUpdate()
        {
            if (boss == null || animator == null) return;
            double now = boss.GameTime;
            TrackAttacks(now);
            EnemyVulnerability v = boss.Vulnerability;
            double staggerStart = v != null ? v.StaggerStart : double.NegativeInfinity;
            double staggerEnd = v != null ? v.StaggerEnd : double.NegativeInfinity;
            double openingEnd = v != null ? v.OpeningEnd : double.NegativeInfinity;

            GatekeeperPose pose = GatekeeperAnimationModel.Evaluate(now, _windows, staggerStart, staggerEnd, openingEnd,
                boss.LastGuardedAt, boss.BlockSeconds, boss.ActiveStep, boss.IsMoving(now), _loops, _lengths,
                boss.HeavyDodgedAt);
            if (pose.State != _shown)
            {
                _shown = pose.State;
                animator.SetInteger(StateId, (int)pose.State);
            }
            animator.Play(_stateHashes[(int)pose.State], 0, pose.Normalized);
            animator.Update(0f);

            // The chop keeps its side: once judged, the boss's facing follows the Disciple, who may have rolled past.
            if (pose.State != GatekeeperAnim.Stagger && pose.State != GatekeeperAnim.Heavy) _facing = boss.FacingDirection;
            if (sprite != null) sprite.flipX = _facing < 0;
        }

        private void TrackAttacks(double now)
        {
            for (int i = 0; i < boss.LiveAttackCount; i++)
            {
                IncomingAttack a = boss.LiveAttackAt(i);
                if (_tracked.Contains(a)) continue;
                _tracked.Add(a);
                _kinds[a] = boss.KindOf(a); // read while it is live: a judged attack forgets its definition
            }
            _windows.Clear();
            for (int i = _tracked.Count - 1; i >= 0; i--)
            {
                IncomingAttack a = _tracked[i];
                var w = new GatekeeperAttackWindow(a.ActiveTime - a.LeadTime, a.ActiveTime, _kinds[a]);
                bool over = now > GatekeeperAnimationModel.AttackEnd(w, _lengths) + _lengths.Hold + 2.0;
                if (a.IsCancelled || over)
                {
                    _tracked.RemoveAt(i);
                    _kinds.Remove(a);
                    continue;
                }
                _windows.Add(w);
            }
        }

        private double Length(GatekeeperAnim s)
        {
            int i = (int)s;
            return clips != null && i < clips.Length && clips[i] != null ? clips[i].length : 0.25;
        }

        private int Frames(GatekeeperAnim s)
        {
            int i = (int)s;
            if (clips == null || i >= clips.Length || clips[i] == null) return 1;
            return Mathf.Max(1, Mathf.RoundToInt(clips[i].length * clips[i].frameRate));
        }
    }
}
