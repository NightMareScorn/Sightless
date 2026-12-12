using Sightless.Core;
using Sightless.Dialogue;
using UnityEngine;

namespace Sightless.Prologue
{
    /// <summary>
    /// ART-05: draws the <see cref="ElderActor"/> with the Elder clips (Elder.controller, built by NpcAnimatorBuilder).
    /// Read-only toward the actor: the pose comes from <see cref="ElderAnimationModel"/> (push back, fall, the follow
    /// model's movement, Elder lines in the dialogue runner). The Animator runs at speed 0 and is set to the computed state
    /// and frame every LateUpdate (its <c>State</c> parameter kept equal). Sprite drawn facing right, flipped by the model.
    /// Usage: beside the ElderActor; <c>animator</c> and <c>sprite</c> on the body child; clips in <see cref="ElderAnim"/> order.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ElderAnimationDriver : MonoBehaviour
    {
        /// <summary>Animator int parameter: the <see cref="ElderAnim"/> shown.</summary>
        public const string STATE = "State";
        private static readonly int StateId = Animator.StringToHash(STATE);
        private static readonly string[] STATE_NAMES = System.Enum.GetNames(typeof(ElderAnim));
        private static int[] _stateHashes;

        [SerializeField] private ElderActor actor;
        [SerializeField] private Animator animator;
        [SerializeField] private SpriteRenderer sprite;
        [Tooltip("Clips in ElderAnim order (Idle … Palm).")]
        [SerializeField] private AnimationClip[] clips = new AnimationClip[6];
        [Tooltip("Dialogue runner: Talk while an Elder line (box or CALL) is up. Optional.")]
        [OptionalReference]
        [SerializeField] private DialogueRunner runner;
        [Tooltip("Walking and talking last this long (s) after they stop, and a loop (Idle, Talk, Walk) off for less keeps its " +
                 "phase: no state switches back and forth from frame to frame (ART-05 playtest).")]
        [SerializeField, Min(0f)] private float holdSeconds = 0.15f;
        [Tooltip("A step shorter than this (u) is not walking.")]
        [SerializeField, Min(0f)] private float walkMinStep = 0.01f;
        [Tooltip("A step longer than this (u) is a push or a teleport, not walking.")]
        [SerializeField, Min(0f)] private float walkMaxStep = 1f;

        private ElderClipLengths _lengths;
        private ElderAnim _shown = (ElderAnim)(-1);
        private LocomotionTracker _walk;
        private LoopClock _loops;
        private BoolHold _talk;

        /// <summary>The state shown last frame.</summary>
        public ElderAnim Shown => _shown;

        private void Awake()
        {
            if (_stateHashes == null)
            {
                _stateHashes = new int[STATE_NAMES.Length];
                for (int i = 0; i < STATE_NAMES.Length; i++) _stateHashes[i] = Animator.StringToHash(STATE_NAMES[i]);
            }
            _lengths = new ElderClipLengths
            {
                Idle = Length(ElderAnim.Idle), Talk = Length(ElderAnim.Talk), Walk = Length(ElderAnim.Walk),
                Pushed = Length(ElderAnim.Pushed), Fall = Length(ElderAnim.Fall),
            };
            if (animator != null) animator.speed = 0f;
            _walk = new LocomotionTracker(holdSeconds, walkMinStep, walkMaxStep);
            _loops = new LoopClock(STATE_NAMES.Length, holdSeconds);
            _talk = new BoolHold(holdSeconds);
        }

        private void OnEnable()
        {
            _walk.Reset(Time.timeAsDouble, transform.position.x);
            _loops.Reset();
            _talk.Reset();
            _shown = (ElderAnim)(-1);
        }

        private void LateUpdate()
        {
            if (actor == null || animator == null) return;
            double now = Time.time;
            ElderFollowModel m = actor.Model;
            bool moving = _walk.Sample(now, actor.transform.position.x);
            bool talking = _talk.Sample(now, IsTalking());
            ElderPose pose = ElderAnimationModel.Evaluate(now, actor.FallenAt, actor.PushedAt, actor.PushSeconds,
                actor.PushDirection, moving, talking, m.Facing, _loops, _lengths);
            if (pose.State != _shown)
            {
                _shown = pose.State;
                animator.SetInteger(StateId, (int)pose.State);
            }
            animator.Play(_stateHashes[(int)pose.State], 0, pose.Normalized);
            animator.Update(0f);
            if (sprite != null) sprite.flipX = pose.FlipX;
        }

        private bool IsTalking()
        {
            if (runner == null) return false;
            DialogueLine line = runner.Sequence.Current;
            if (line != null && line.Speaker == DialogueSpeakerId.Elder) return true;
            CallChannel call = runner.Call;
            return call != null && call.Current != null && call.Current.Speaker == DialogueSpeakerId.Elder
                   && call.IsShowing(runner.Now);
        }

        private double Length(ElderAnim s)
        {
            int i = (int)s;
            return clips != null && i < clips.Length && clips[i] != null ? clips[i].length : 0.25;
        }
    }
}
