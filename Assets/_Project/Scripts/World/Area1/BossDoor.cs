using System;
using Sightless.Core;
using Sightless.Dialogue;
using Sightless.Input;
using Sightless.Player;
using Sightless.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Sightless.World
{
    /// <summary>
    /// The door of The Gatekeeper, temporary (LD-02 spec F; the fight is DEV-15): standing at it shows the small E of a
    /// Shrine; E darkens the screen, then a line says the boss is not made yet and R plays the area again from the start.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BossDoor : MonoBehaviour
    {
        [SerializeField] private PlayerHealth health;
        [Tooltip("The player's sensor: its body box.")]
        [SerializeField] private PlayerHazardSensor sensor;
        [SerializeField] private InputReader input;
        [SerializeField] private ScreenFader fader;
        [Tooltip("E belongs to a dialogue while it captures it.")]
        [OptionalReference]
        [SerializeField] private DialogueRunner dialogue;
        [Tooltip("The small E.")]
        [SerializeField] private SpriteRenderer prompt;
        [Tooltip("The line over the black screen (a canvas above the screen fade).")]
        [SerializeField] private Text message;
        [Tooltip("Zone where E works, u: a box this wide and tall standing on this object's position.")]
        [SerializeField] private Vector2 zoneSize = new Vector2(2f, 3f);
        [SerializeField, Min(0f)] private float fadeSeconds = 0.6f;
        [SerializeField, TextArea] private string text = "The Gatekeeper — DEV-15 (chưa làm). R: chơi lại từ Ash Shrine";

        private readonly FadeTimeline _fade = new FadeTimeline();
        private Func<bool> _lock;
        private Func<float> _darkness;

        /// <summary>The zone in world space.</summary>
        public Rect Zone
        {
            get
            {
                Vector2 p = transform.position;
                return new Rect(p.x - zoneSize.x * 0.5f, p.y, zoneSize.x, zoneSize.y);
            }
        }
        /// <summary>True once E was pressed here.</summary>
        public bool IsEntered { get; private set; }
        /// <summary>True when the screen is black and R works.</summary>
        public bool IsWaitingForRestart { get; private set; }
        /// <summary>True when E would act now.</summary>
        public bool MayEnter => !IsEntered && health != null && sensor != null && ShrineRules.MayInteract(
            ZoneOverlap.Overlaps(sensor.BodyRect, Zone), dialogue != null && dialogue.CapturesInteract, health.IsPlaying,
            health.ControlsLocked);

        private void OnEnable()
        {
            _lock ??= () => IsEntered;
            _darkness ??= () => DarknessAt(Time.unscaledTimeAsDouble);
            if (input != null) input.InteractPressed += OnInteract;
            if (health != null) health.AddControlLock(_lock);
            if (fader != null) fader.AddSource(_darkness);
            if (message != null) message.enabled = false;
        }

        private void OnDisable()
        {
            if (input != null) input.InteractPressed -= OnInteract;
            if (health != null) health.RemoveControlLock(_lock);
            if (fader != null) fader.RemoveSource(_darkness);
        }

        private void OnInteract() => Enter(Time.unscaledTimeAsDouble);

        /// <summary>E pressed at <paramref name="now"/>. Returns true when it acted.</summary>
        public bool Enter(double now)
        {
            if (!MayEnter) return false;
            IsEntered = true;
            _fade.OutSeconds = LifeTimings.Seconds(fadeSeconds);
            _fade.Start(now);
            return true;
        }

        /// <summary>Darkness at <paramref name="now"/>: rises over the fade, then stays 1.</summary>
        public float DarknessAt(double now) =>
            !IsEntered ? 0f : IsWaitingForRestart || now >= _fade.StartTime + _fade.OutSeconds ? 1f : _fade.Darkness(now);

        private void Update()
        {
            Step(Time.unscaledTimeAsDouble);
            Keyboard kb = Keyboard.current;
            if (IsWaitingForRestart && kb != null && kb.rKey.wasPressedThisFrame)
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        /// <summary>One frame at <paramref name="now"/> (Update; tests call it directly).</summary>
        public void Step(double now)
        {
            if (prompt != null) prompt.enabled = MayEnter;
            if (!IsEntered || IsWaitingForRestart || _fade.Tick(now) != FadeEvent.Black) return;
            IsWaitingForRestart = true;
            if (message == null) return;
            message.text = text;
            message.enabled = true;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.9f, 0.3f, 0.2f, 0.9f);
            Rect r = Zone;
            Gizmos.DrawWireCube(r.center, new Vector3(r.width, r.height, 0f));
        }
    }
}
