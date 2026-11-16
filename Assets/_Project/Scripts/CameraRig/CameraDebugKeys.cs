using UnityEngine;
using UnityEngine.InputSystem;

namespace Sightless.CameraRig
{
    /// <summary>
    /// Sandbox-only keys for the GD-07 camera checks: H = normal hit shake (2 px), G = heavy hit
    /// (3 px), C = counter (1 px), B = bump 3 px down. Draws a small screen-space readout, which
    /// also serves as the "HUD must not shake" reference: it never moves while the world shakes.
    /// </summary>
    public sealed class CameraDebugKeys : MonoBehaviour
    {
        private static readonly Vector2 BUMP_DOWN = new Vector2(0f, -3f);

        [SerializeField] private GameCamera gameCamera;

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null || gameCamera == null) return;
            if (kb.hKey.wasPressedThisFrame) gameCamera.Shake(ShakeKind.Hit);
            if (kb.gKey.wasPressedThisFrame) gameCamera.Shake(ShakeKind.HeavyHit);
            if (kb.cKey.wasPressedThisFrame) gameCamera.Shake(ShakeKind.Counter);
            if (kb.bKey.wasPressedThisFrame) gameCamera.Bump(BUMP_DOWN);
        }

        private void OnGUI()
        {
            if (gameCamera == null) return;
            Vector2 lag = gameCamera.Lag;
            Vector2Int px = gameCamera.ShakePixels;
            GUI.Label(new Rect(8, 8, 760, 22),
                $"CAMERA (GD-07)  room {gameCamera.CurrentRoom + 1}  lag {lag.x:+0.00;-0.00},{lag.y:+0.00;-0.00} u  " +
                $"look-down {gameCamera.LookDown:0.0} u  shake {px.x},{px.y} px   H/G/C: shake  B: bump");
        }
    }
}
