using System.Collections.Generic;
using Sightless.Player;
using UnityEngine;

namespace Sightless.Prologue
{
    /// <summary>
    /// The Elder in the scene (LD-01 spec C): a placeholder block named <c>Elder</c> (ART-05 replaces the sprite) moved by
    /// <see cref="ElderFollowModel"/> along the ground. No collider: it never blocks, is never hit. Placeholder looks: a
    /// blink after a push back, lying down after a fall. The Prologue director gives the orders.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ElderActor : MonoBehaviour
    {
        [SerializeField] private PrologueConfig config;
        [Tooltip("The Disciple (feet = its transform).")]
        [SerializeField] private PlayerMotor disciple;
        [Tooltip("Placeholder body; flipped to the way the Elder faces, blinks after a push back.")]
        [SerializeField] private SpriteRenderer body;
        [Tooltip("Walkable x ranges for the Elder's centre (min, max), worked out by the builder from the map.")]
        [SerializeField] private List<Vector2> walkable = new List<Vector2>();
        [Tooltip("Feet y on the ground.")]
        [SerializeField] private float groundY = 1f;
        [SerializeField, Min(0f)] private float pushBlinkSeconds = 0.6f;
        [SerializeField, Min(1f)] private float pushBlinkHz = 10f;
        [Tooltip("Lying down turns the body about its feet: lift it by half its width so it lies on the floor.")]
        [SerializeField, Min(0f)] private float fallenLift = 0.4f;

        private ElderFollowModel _model;
        private float _blinkUntil = float.NegativeInfinity;
        private bool _fallen;

        /// <summary>The model (valid after Awake).</summary>
        public ElderFollowModel Model => EnsureModel();
        /// <summary>True after <see cref="Fall"/> until <see cref="StandUp"/>.</summary>
        public bool IsFallen => _fallen;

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
            transform.position = new Vector3(m.X, FeetY, transform.position.z);
            if (body == null) return;
            if (!_fallen) body.flipX = m.Facing < 0;
            body.enabled = Time.time >= _blinkUntil || (Time.time * pushBlinkHz) % 1f < 0.5f;
        }

        /// <summary>Follows the Disciple.</summary>
        public void Follow() => EnsureModel().Follow();

        /// <summary>Walks (or runs) to <paramref name="x"/> and stays.</summary>
        public void Hold(float x, bool run = false) => EnsureModel().Hold(x, run);

        /// <summary>Walks ahead to <paramref name="x"/> at <paramref name="speed"/> u/s and stays (beat 7).</summary>
        public void Lead(float x, float speed) => EnsureModel().Hold(x, speed);

        /// <summary>Turns to <paramref name="direction"/> (sign).</summary>
        public void Face(int direction)
        {
            EnsureModel().Face(direction);
            if (body != null && !_fallen) body.flipX = EnsureModel().Facing < 0;
        }

        /// <summary>Puts the Elder at <paramref name="x"/> at once.</summary>
        public void Place(float x)
        {
            EnsureModel().Place(x);
            transform.position = new Vector3(x, FeetY, transform.position.z);
        }

        private float FeetY => groundY + (_fallen ? fallenLift : 0f);

        /// <summary>Pushed toward <paramref name="direction"/> (beat 6: back to the left; beat 7: out from under the beam to the right): steps and blinks.</summary>
        public void PushBack(float distance, int direction = -1)
        {
            EnsureModel().PushBack(distance, direction);
            transform.position = new Vector3(EnsureModel().X, FeetY, transform.position.z);
            _blinkUntil = Time.time + pushBlinkSeconds;
        }

        /// <summary>Falls (beat 8): lies down.</summary>
        public void Fall()
        {
            _fallen = true;
            transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            transform.position = new Vector3(transform.position.x, FeetY, transform.position.z);
        }

        /// <summary>Stands again (debug jump).</summary>
        public void StandUp()
        {
            _fallen = false;
            transform.rotation = Quaternion.identity;
            transform.position = new Vector3(transform.position.x, FeetY, transform.position.z);
        }
    }
}
