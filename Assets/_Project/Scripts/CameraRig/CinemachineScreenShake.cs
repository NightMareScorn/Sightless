using Unity.Cinemachine;
using UnityEngine;

namespace Sightless.CameraRig
{
    /// <summary>
    /// Adds the <see cref="ScreenShaker"/> offset to a Cinemachine camera at the end of its pipeline
    /// (as a correction, so damping never smears it). Put it on every room camera.
    /// </summary>
    [AddComponentMenu("Sightless/Cinemachine Screen Shake")]
    public sealed class CinemachineScreenShake : CinemachineExtension
    {
        [SerializeField] private ScreenShaker shaker;

        /// <inheritdoc />
        protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam,
            CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
        {
            if (stage != CinemachineCore.Stage.Finalize || shaker == null) return;
            Vector2 o = shaker.CurrentOffset;
            if (o != Vector2.zero) state.PositionCorrection += new Vector3(o.x, o.y, 0f);
        }
    }
}
