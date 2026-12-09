using UnityEngine;
using UnityEngine.InputSystem;

namespace Sightless.Player
{
    /// <summary>
    /// Sandbox-only health keys (DEV-08): F5 takes 20 health (can kill), F6 fills health and Tea (stands in for the Shrine),
    /// F7 sets the Tea charges to 0. Not a game system.
    /// </summary>
    public sealed class HealthSandboxKeys : MonoBehaviour
    {
        [SerializeField] private PlayerHealth health;
        [SerializeField, Min(0)] private int damage = 20;

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null || health == null || health.Model == null) return;
            double now = health.Now;
            if (kb.f5Key.wasPressedThisFrame)
            {
                Debug.Log($"[Sandbox] F5: -{damage} health.", this);
                health.TakeDamage(damage, now);
            }
            if (kb.f6Key.wasPressedThisFrame)
            {
                health.RefillAll();
                Debug.Log("[Sandbox] F6: full health and Tea (Shrine).", this);
            }
            if (kb.f7Key.wasPressedThisFrame)
            {
                health.SetTeaCharges(0);
                Debug.Log("[Sandbox] F7: Tea charges set to 0.", this);
            }
        }
    }
}
