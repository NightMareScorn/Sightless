using Sightless.Player;
using Unity.Cinemachine;
using UnityEngine;

namespace Sightless.CameraRig
{
    /// <summary>
    /// Applies GDD 2.10 to one Cinemachine camera: framing, dead zones, hard limits and damping from
    /// <see cref="CameraConfig"/> (re-applied every frame, so tuning the asset in Play mode works),
    /// plus horizontal look-ahead by the Disciple's velocity, fed in as the composer's target offset.
    /// A jump of the target farther than <see cref="CameraConfig.CutDistance"/> in one frame
    /// (teleport, respawn) cuts the camera instead of sliding.
    /// </summary>
    [RequireComponent(typeof(CinemachineCamera), typeof(CinemachinePositionComposer))]
    [DisallowMultipleComponent]
    public sealed class PlayerCameraFollow : MonoBehaviour
    {
        [SerializeField] private CameraConfig config;
        [Tooltip("The Disciple. Its transform (feet) is the follow target; its velocity drives the look-ahead.")]
        [SerializeField] private PlayerMotor player;

        private CinemachineCamera _vcam;
        private CinemachinePositionComposer _composer;
        private VelocityLookahead _lookahead;
        private Vector3 _lastTargetPosition;
        private bool _hasLast;

        /// <summary>Current look-ahead offset, u (diagnostics).</summary>
        public float LookaheadOffset => _lookahead?.Offset ?? 0f;

        private void Awake()
        {
            _vcam = GetComponent<CinemachineCamera>();
            _composer = GetComponent<CinemachinePositionComposer>();
            _lookahead = new VelocityLookahead(0f, 0f, 0f);
        }

        private void OnEnable()
        {
            if (player != null) _vcam.Follow = player.transform;
            _hasLast = false;
        }

        private void Update()
        {
            if (config == null || player == null) return;

            ApplyComposition();

            _lookahead.Configure(config.LookaheadTime, config.LookaheadMax, config.LookaheadSettleTime);
            Vector3 target = player.transform.position;
            if (_hasLast && (target - _lastTargetPosition).sqrMagnitude > config.CutDistance * config.CutDistance)
            {
                _lookahead.Reset();
                _vcam.PreviousStateIsValid = false; // cut, do not slide across the dark
            }
            _lastTargetPosition = target;
            _hasLast = true;

            float offset = _lookahead.Step(player.Velocity.x, Time.deltaTime);
            _composer.TargetOffset = new Vector3(offset, 0f, 0f);
        }

        private void ApplyComposition()
        {
            CameraFraming f = CameraFramingMath.Compute(config);
            ScreenComposerSettings c = _composer.Composition;
            c.ScreenPosition = f.ScreenPosition;
            c.DeadZone.Enabled = true;
            c.DeadZone.Size = f.DeadZoneSize;
            c.HardLimits.Enabled = true;
            c.HardLimits.Size = f.HardLimitSize;
            c.HardLimits.Offset = f.HardLimitOffset;
            _composer.Composition = c;
            _composer.Damping = new Vector3(config.Damping.x, config.Damping.y, 0f);
            _composer.Lookahead.Enabled = false; // ours is velocity-based and capped
        }
    }
}
