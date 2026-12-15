using System;
using Sightless.CameraRig;
using Sightless.Combat;
using Sightless.Core;
using Sightless.Player;
using Sightless.UI;
using UnityEngine;

namespace Sightless.World
{
    /// <summary>
    /// Moves the Disciple from one Shrine to another (GDD 5.3; DEV-14 spec B, Q3): 0.3 s to black, then on the black screen
    /// every pending enemy attack is dropped, the Disciple is put at the target's stand point and the camera cuts (no
    /// slide), then 0.3 s back to light. Controls locked and invulnerable throughout. Enemies are not reset and nothing is
    /// refilled. Real time (<c>Time.unscaledTimeAsDouble</c>), like the menu.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShrineTeleporter : MonoBehaviour
    {
        [SerializeField] private PlayerHealth health;
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private CombatDirector combat;
        [OptionalReference]
        [SerializeField] private RoomTracker rooms;
        [OptionalReference]
        [SerializeField] private GameCamera gameCamera;
        [Tooltip("Optional: draws the fade.")]
        [OptionalReference]
        [SerializeField] private ScreenFader fader;
        [SerializeField, Min(0f)] private float fadeOutSeconds = 0.3f;
        [SerializeField, Min(0f)] private float fadeInSeconds = 0.3f;

        private readonly FadeTimeline _fade = new FadeTimeline();
        private Func<bool> _busy;
        private Func<float> _darkness;
        private Vector2 _target;
        private Func<double> _clock;

        /// <summary>True from <see cref="Begin"/> until the screen is light again.</summary>
        public bool IsTeleporting => _fade.IsRunning;
        /// <summary>Darkness now, 0..1.</summary>
        public float Darkness => _fade.Darkness(Now);
        /// <summary>Where the last teleport went.</summary>
        public Vector2 LastTarget => _target;

        /// <summary>The teleport reached the black screen and moved the Disciple.</summary>
        public event Action<Vector2> Moved;

        private double Now => _clock != null ? _clock() : Time.unscaledTimeAsDouble;

        /// <summary>Replaces the real-time clock (tests).</summary>
        public void SetClock(Func<double> clock) => _clock = clock;

        private void Awake()
        {
            _busy = () => _fade.IsRunning;
            _darkness = () => Darkness;
        }

        private void OnEnable()
        {
            if (_busy == null) Awake();
            if (health != null) health.AddControlLock(_busy);
            if (combat != null) combat.AddInvulnerability(_busy);
            if (fader != null) fader.AddSource(_darkness);
        }

        private void OnDisable()
        {
            if (health != null) health.RemoveControlLock(_busy);
            if (combat != null) combat.RemoveInvulnerability(_busy);
            if (fader != null) fader.RemoveSource(_darkness);
        }

        /// <summary>Starts a teleport to <paramref name="feet"/>. False when one is already running.</summary>
        public bool Begin(Vector2 feet)
        {
            if (_fade.IsRunning) return false;
            _target = feet;
            _fade.OutSeconds = LifeTimings.Seconds(fadeOutSeconds);
            _fade.InSeconds = LifeTimings.Seconds(fadeInSeconds);
            _fade.Start(Now);
            return true;
        }

        private void Update() => Step();

        /// <summary>One frame (Update; tests call it directly).</summary>
        public void Step()
        {
            switch (_fade.Tick(Now))
            {
                case FadeEvent.Black:
                    Cut();
                    break;
                case FadeEvent.Done:
                    Debug.Log("[ShrineTeleporter] arrived.", this);
                    break;
            }
        }

        private void Cut()
        {
            combat?.CancelEnemyAttacks();
            if (motor != null) motor.Teleport(_target);
            else if (health != null) health.transform.position = _target;
            if (rooms != null) rooms.UpdateRoom(_target);
            if (gameCamera != null) gameCamera.CutToPlayer();
            Debug.Log($"[ShrineTeleporter] moved to ({_target.x:0.0}, {_target.y:0.0}).", this);
            Moved?.Invoke(_target);
        }
    }
}
