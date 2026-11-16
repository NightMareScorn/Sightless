using UnityEngine;
using UnityEngine.InputSystem;

namespace Sightless.CameraRig
{
    /// <summary>
    /// Sandbox-only keys for the GD-07 camera checks: H = normal hit shake (2 px), G = heavy hit
    /// (3 px), C = counter (1 px). Draws a small screen-space readout, which also serves as the
    /// "HUD must not shake" reference: it never moves while the world shakes.
    /// </summary>
    public sealed class CameraDebugKeys : MonoBehaviour
    {
        [SerializeField] private ScreenShaker shaker;
        [SerializeField] private PlayerCameraFollow follow;
        [SerializeField] private CameraRoomTracker rooms;

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null || shaker == null) return;
            if (kb.hKey.wasPressedThisFrame) shaker.Shake(ShakeKind.Hit);
            if (kb.gKey.wasPressedThisFrame) shaker.Shake(ShakeKind.HeavyHit);
            if (kb.cKey.wasPressedThisFrame) shaker.Shake(ShakeKind.Counter);
        }

        private void OnGUI()
        {
            float look = follow != null ? follow.LookaheadOffset : 0f;
            int room = rooms != null ? rooms.CurrentRoom : -1;
            Vector2 shake = shaker != null ? shaker.CurrentOffset * 32f : Vector2.zero;
            GUI.Label(new Rect(8, 8, 520, 22),
                $"CAMERA (GD-07)  room {room + 1}  look-ahead {look:+0.00;-0.00} u  shake {shake.x:0},{shake.y:0} px   H/G/C: shake");
        }
    }
}
