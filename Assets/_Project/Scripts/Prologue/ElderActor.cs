using System.Collections.Generic;
using Sightless.Player;
using UnityEngine;
using UnityEngine.Serialization;

namespace Sightless.Prologue
{
    /// <summary>
    /// The Elder in the scene (LD-01 spec C), moved by <see cref="ElderFollowModel"/> along the ground. No collider: it
    /// never blocks, is never hit. The Prologue director gives the orders. It only records what happened (a push back and
    /// its direction, a fall); <see cref="ElderAnimationDriver"/> draws it (ART-05: chr_elder_* clips).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ElderActor : MonoBehaviour
    {
        [SerializeField] private PrologueConfig config;
        [Tooltip("The Disciple (feet = its transform).")]
        [SerializeField] private PlayerMotor disciple;
        [Tooltip("Walkable x ranges for the Elder's centre (min, max), worked out by the builder from the map.")]
        [SerializeField] private List<Vector2> walkable = new List<Vector2>();
        [Tooltip("Feet y on the ground.")]
        [SerializeField] private float groundY = 1f;
        [Tooltip("How long the Elder shows being pushed back (s).")]
        [FormerlySerializedAs("pushBlinkSeconds")]
        [SerializeField, Min(0f)] private float pushSeconds = 0.6f;

        private ElderFollowModel _model;
        private float _pushedAt = float.NegativeInfinity;
        private int _pushDirection = -1;
        private float _fallenAt = float.NegativeInfinity;
        private bool _fallen;

        /// <summary>The model (valid after Awake).</summary>
        public ElderFollowModel Model => EnsureModel();
        /// <summary>True after <see cref="Fall"/> until <see cref="StandUp"/>.</summary>
        public bool IsFallen => _fallen;
        /// <summary>Time.time of the last push back (−∞ if none).</summary>
        public float PushedAt => _pushedAt;
        /// <summary>How long a push back is shown (s).</summary>
        public float PushSeconds => pushSeconds;
        /// <summary>Way of the last push back (sign).</summary>
        public int PushDirection => _pushDirection;
        /// <summary>Time.time of the fall (−∞ while standing).</summary>
        public float FallenAt => _fallenAt;

        private PrologueSettings Settings => config != null ? config.Settings : PrologueSettings.Default;

        private ElderFollowModel EnsureModel()
        {
            if (_model == null) _model = new ElderFollowModel(walkable, Settings, transform.position.x);
            return _model;
        }

        private void Awake() => EnsureModel();

        private void Update() => Step(Time.deltaTime);

        /// <summary>One frame (Update; tests call it directly).</summary>
        public void Step(float deltaTime)
        {
            ElderFollowModel m = EnsureModel();
            m.Settings = Settings;
            if (!_fallen && disciple != null)
                m.Step(disciple.transform.position.x, disciple.isActiveAndEnabled && disciple.Config != null
                    ? disciple.FacingDirection : 1, deltaTime);
            else if (!_fallen && m.Mode == ElderMode.Hold)
                m.Step(m.X, m.Facing, deltaTime); // a hold needs no Disciple (tests)
            transform.position = new Vector3(m.X, groundY, transform.position.z);
        }

        /// <summary>Follows the Disciple.</summary>
        public void Follow() => EnsureModel().Follow();

        /// <summary>Walks (or runs) to <paramref name="x"/> and stays.</summary>
        public void Hold(float x, bool run = false) => EnsureModel().Hold(x, run);

        /// <summary>Walks ahead to <paramref name="x"/> at <paramref name="speed"/> u/s and stays (beat 7).</summary>
        public void Lead(float x, float speed) => EnsureModel().Hold(x, speed);

        /// <summary>Turns to <paramref name="direction"/> (sign).</summary>
        public void Face(int direction) => EnsureModel().Face(direction);

        /// <summary>Puts the Elder at <paramref name="x"/> at once.</summary>
        public void Place(float x)
        {
            EnsureModel().Place(x);
            transform.position = new Vector3(x, groundY, transform.position.z);
        }

        /// <summary>Pushed toward <paramref name="direction"/> (beat 6: back to the left; beat 7: out from under the beam to the right).</summary>
        public void PushBack(float distance, int direction = -1)
        {
            EnsureModel().PushBack(distance, direction);
            transform.position = new Vector3(EnsureModel().X, groundY, transform.position.z);
            _pushedAt = Time.time;
            _pushDirection = direction < 0 ? -1 : 1;
        }

        /// <summary>Falls (beat 8): lies on the floor (the Fall clip ends lying down).</summary>
        public void Fall()
        {
            if (!_fallen) _fallenAt = Time.time;
            _fallen = true;
        }

        /// <summary>Stands again (debug jump).</summary>
        public void StandUp()
        {
            _fallen = false;
            _fallenAt = float.NegativeInfinity;
            _pushedAt = float.NegativeInfinity;
        }
    }
}
