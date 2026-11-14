using UnityEngine;
using UnityEngine.InputSystem;

namespace Sightless.Player
{
    /// <summary>
    /// Sandbox-only debug keys, kept out of the Player prefab: 1-9 teleport the player to
    /// <see cref="warpPoints"/>, R returns to the first warp point. Lives on a scene object so the
    /// real input path (InputReader → PlayerMotorInputBinder) stays the only gameplay input.
    /// </summary>
    public sealed class SandboxWarpKeys : MonoBehaviour
    {
        [Tooltip("Motor to teleport. If empty, the first PlayerMotor in the scene is used.")]
        [SerializeField] private PlayerMotor motor;

        [Tooltip("Warp targets (feet positions) for keys 1-9; R returns to the first.")]
        [SerializeField] private Transform[] warpPoints = new Transform[0];

        private void Awake()
        {
            if (motor == null) motor = FindFirstObjectByType<PlayerMotor>();
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null || motor == null) return;

            for (int i = 0; i < warpPoints.Length && i < 9; i++)
            {
                if (warpPoints[i] != null && kb[Key.Digit1 + i].wasPressedThisFrame)
                    motor.Teleport(warpPoints[i].position);
            }

            if (kb.rKey.wasPressedThisFrame && warpPoints.Length > 0 && warpPoints[0] != null)
                motor.Teleport(warpPoints[0].position);
        }
    }
}
