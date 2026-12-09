using UnityEngine;
using UnityEngine.InputSystem;

namespace Sightless.Enemies
{
    /// <summary>
    /// Sandbox-only enemy picker (DEV-07): keys 1, 2, 3 switch the first three enemies on and off (switching one
    /// on respawns it at full health with its rhythm restarted); 0 respawns every enemy at full health.
    /// Not a game system.
    /// </summary>
    public sealed class CombatSandboxKeys : MonoBehaviour
    {
        [Tooltip("Enemy for key 1, 2, 3, ... in order.")]
        [SerializeField] private RhythmEnemy[] enemies = new RhythmEnemy[0];

        /// <summary>The enemies, in key order.</summary>
        public RhythmEnemy[] Enemies => enemies;

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            for (int i = 0; i < enemies.Length && i < 9; i++)
                if (enemies[i] != null && kb[Key.Digit1 + i].wasPressedThisFrame) Toggle(enemies[i]);

            if (kb.digit0Key.wasPressedThisFrame)
                foreach (RhythmEnemy e in enemies)
                    if (e != null) Respawn(e);
        }

        private static void Toggle(RhythmEnemy enemy)
        {
            bool on = !enemy.gameObject.activeSelf;
            enemy.gameObject.SetActive(on);
            Debug.Log($"[Sandbox] {enemy.name} {(on ? "on, full health" : "off")}.", enemy);
        }

        private static void Respawn(RhythmEnemy enemy)
        {
            enemy.gameObject.SetActive(false);
            enemy.gameObject.SetActive(true);
            Debug.Log($"[Sandbox] {enemy.name} respawned at full health.", enemy);
        }
    }
}
