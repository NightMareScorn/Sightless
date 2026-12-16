using System;
using Sightless.Dialogue;
using Sightless.Player;
using Sightless.UI;
using UnityEngine;

namespace Sightless.World
{
    /// <summary>
    /// The opening of Area 1 (LD-02 spec C), once each time the scene loads: the Disciple lies in black, the screen lights up,
    /// the Master says their lines, the courtyard gate opens, the controls come back. Order in <see cref="OpeningTimeline"/>.
    /// A dream wake does not play it again.
    /// </summary>
    [DefaultExecutionOrder(35)] // after the DialogueRunner (30): its lines end before this asks; before PlayerHealth (40)
    [DisallowMultipleComponent]
    public sealed class Area1Intro : MonoBehaviour
    {
        [SerializeField] private PlayerHealth health;
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private DialogueRunner dialogue;
        [SerializeField] private ScreenFader fader;
        [SerializeField] private CourtyardGate gate;
        [Tooltip("The Master's lines, in order (dialogue table ids).")]
        [SerializeField] private string[] lines = { "H1-01", "H1-02", "H1-03" };
        [Tooltip("Black to light, s.")]
        [SerializeField, Min(0f)] private float fadeInSeconds = 1f;
        [Tooltip("From the gate opening to the controls coming back, s.")]
        [SerializeField, Min(0f)] private float gateSeconds = 0.4f;

        private OpeningTimeline _timeline;
        private Func<bool> _lock;
        private Func<float> _darkness;

        /// <summary>The order of things (made on first use).</summary>
        public OpeningTimeline Timeline => _timeline ??= new OpeningTimeline(fadeInSeconds, gateSeconds);

        private void OnEnable()
        {
            _lock ??= () => Timeline.LocksControls;
            _darkness ??= () => Timeline.Darkness(Time.unscaledTimeAsDouble);
            if (health != null) health.AddControlLock(_lock);
            if (fader != null) fader.AddSource(_darkness);
        }

        private void OnDisable()
        {
            if (health != null) health.RemoveControlLock(_lock);
            if (fader != null) fader.RemoveSource(_darkness);
        }

        private void Start()
        {
            if (motor != null) motor.Face(1);
        }

        private void Update() => Step(Time.unscaledTimeAsDouble);

        /// <summary>One frame at <paramref name="now"/> (Update; tests call it directly).</summary>
        public void Step(double now)
        {
            if (Timeline.Stage == OpeningStage.Done) return;
            if (!Timeline.Step(now, dialogue != null && dialogue.CapturesInteract)) return;
            if (Timeline.Stage == OpeningStage.Talking) dialogue?.PlaySequence(lines);
            else if (Timeline.Stage == OpeningStage.GateOpen) gate?.Open();
        }
    }
}
