using Sightless.Core.Timing;
using Sightless.Core;
using UnityEngine;

namespace Sightless.Dialogue
{
    /// <summary>
    /// Draws a standing character with two clips (LD-02: the Master): idle, and talk while one of their lines is in the
    /// dialogue box. The Animator runs at speed 0 and is set to the state and frame every LateUpdate, like the Elder's
    /// driver. States 0 = Idle, 1 = Talk of the controller NpcAnimatorBuilder makes. No body: nothing hits or blocks them.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NpcTalkDriver : MonoBehaviour
    {
        private static readonly int StateId = Animator.StringToHash("State");
        private static readonly int[] STATES = { Animator.StringToHash("Idle"), Animator.StringToHash("Talk") };

        [SerializeField] private DialogueSpeakerId speaker = DialogueSpeakerId.Master;
        [SerializeField] private DialogueRunner runner;
        [SerializeField] private Animator animator;
        [Tooltip("The Idle and the Talk clip.")]
        [SerializeField] private AnimationClip[] clips = new AnimationClip[2];

        private double _since;

        /// <summary>True while the talk clip is shown.</summary>
        public bool IsTalking { get; private set; }

        /// <summary>True while a line of this character is in the box.</summary>
        public bool ShouldTalk
        {
            get
            {
                DialogueLine line = runner != null ? runner.Sequence.Current : null;
                return line != null && line.Speaker == speaker;
            }
        }

        private void Awake()
        {
            if (animator != null) animator.speed = 0f;
            _since = GamePause.UnscaledNow;
        }

        private void LateUpdate()
        {
            if (animator == null) return;
            double now = GamePause.UnscaledNow;
            bool talk = ShouldTalk;
            if (talk != IsTalking)
            {
                IsTalking = talk;
                _since = now;
            }
            int state = talk ? 1 : 0;
            double length = clips.Length > state && clips[state] != null ? clips[state].length : 1.0;
            animator.SetInteger(StateId, state);
            animator.Play(STATES[state], 0, (float)((now - _since) / length % 1.0));
            animator.Update(0f);
        }
    }
}
