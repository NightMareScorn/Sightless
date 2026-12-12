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

        private ElderClipLengths _lengths;
        private ElderAnim _shown = (ElderAnim)(-1);
        private double _loopStart;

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
        }

        private void LateUpdate()
        {
            if (actor == null || animator == null) return;
            double now = Time.time;
            ElderFollowModel m = actor.Model;
            ElderPose pose = ElderAnimationModel.Evaluate(now, actor.FallenAt, actor.PushedAt, actor.PushSeconds,
                actor.PushDirection, m.IsMoving, IsTalking(), m.Facing, _loopStart, _lengths);
            if (pose.State != _shown)
            {
                if (pose.State == ElderAnim.Idle || pose.State == ElderAnim.Walk || pose.State == ElderAnim.Talk)
                {
                    _loopStart = now;
                    pose = new ElderPose(pose.State, 0f, pose.FlipX);
                }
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
