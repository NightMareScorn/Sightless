using Sightless.Core;
using Sightless.Player;
using UnityEngine;

namespace Sightless.CameraRig
{
    /// <summary>
    /// Scene entry point for screen shake (GDD 2.10). Gameplay calls <see cref="Shake"/>; every room
    /// camera reads <see cref="CurrentOffset"/> through <see cref="CinemachineScreenShake"/>. Only the
    /// world camera moves; HUD in screen space stays still. Shake is feedback only: call it at or
    /// after the hit, never before (it must never act as a cue).
    /// </summary>
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    public sealed class ScreenShaker : MonoBehaviour
    {
        private const float PIXELS_PER_UNIT = 32f;

        [SerializeField] private CameraConfig config;
        [Tooltip("Settings \"Screen shake\": 0, 0.5 or 1.")]
        [SerializeField, Range(0f, 1f)] private float intensity = 1f;
        [Tooltip("Optional: shakes on a hard landing (fall > 8 u).")]
        [OptionalReference]
        [SerializeField] private PlayerMotor player;

        private readonly ScreenShakeModel _model = new ScreenShakeModel();

        /// <summary>This frame's offset of the world camera, u (whole pixels).</summary>
        public Vector2 CurrentOffset { get; private set; }

        /// <summary>Settings "Screen shake" (0..1).</summary>
        public float Intensity
        {
            get => intensity;
            set => intensity = Mathf.Clamp01(value);
        }

        /// <summary>Starts the preset for <paramref name="kind"/>, replacing any running shake.</summary>
        public void Shake(ShakeKind kind)
        {
            if (config != null) _model.Start(config.Shake(kind));
        }

        private void OnEnable()
        {
            if (player != null) player.HardLanded += OnHardLanded;
        }

        private void OnDisable()
        {
            if (player != null) player.HardLanded -= OnHardLanded;
            _model.Stop();
            CurrentOffset = Vector2.zero;
        }

        private void Update()
        {
            if (config != null) _model.MaxPixels = config.ShakeMaxPixels;
            _model.Intensity = intensity;
            Vector2Int px = _model.Step(Time.deltaTime);
            CurrentOffset = new Vector2(px.x / PIXELS_PER_UNIT, px.y / PIXELS_PER_UNIT);
        }

        private void OnHardLanded() => Shake(ShakeKind.HardLanding);
    }
}
