using Sightless.Combat;
using UnityEngine;

namespace Sightless.Enemies
{
    /// <summary>
    /// AI Sandbox readout (DEV-25 H): one line per patrolling enemy, its state ("Tuần tra / Áp sát / Ra đòn / Mất dấu"),
    /// where it stands, how far the player is, whether it sees the player and for how long it has not. Drawn in the Editor
    /// only: in a player build this component draws nothing.
    /// </summary>
    public sealed class AiDebugReadout : MonoBehaviour
    {
        [SerializeField] private CombatDirector combat;
        [SerializeField] private EnemyAi[] enemies = new EnemyAi[0];
        [SerializeField, Min(8)] private int fontSize = 14;
        [Tooltip("Below the HUD (px from the top).")]
        [SerializeField, Min(0)] private int top = 90;

#if UNITY_EDITOR
        private GUIStyle _style;

        private void OnGUI()
        {
            _style ??= new GUIStyle(GUI.skin.label) { fontSize = fontSize, normal = { textColor = Color.white } };
            float playerX = combat != null && combat.Player != null ? combat.Player.position.x : float.NaN;
            GUILayout.BeginArea(new Rect(10, top, 900, 40 + (enemies.Length + 2) * (fontSize + 8)));
            GUILayout.Label("DEV-25 AI Sandbox   F5: -20 HP   F6: full HP + Tea   F7: Tea 0   (gizmos: patrol, 8 u / 14 u)",
                _style);
            foreach (EnemyAi ai in enemies)
            {
                if (ai == null) continue;
                if (!ai.isActiveAndEnabled)
                {
                    GUILayout.Label($"{ai.name}: (dead / off)", _style);
                    continue;
                }
                EnemyAiModel m = ai.Model;
                float dx = float.IsNaN(playerX) ? float.NaN : Mathf.Abs(playerX - ai.transform.position.x);
                string sees = m.SeesPlayer ? "sees" : m.State == EnemyAiState.Chase ? $"unseen {m.UnseenFor:0.0} s" : "-";
                string pause = m.PauseLeft > 0f ? $"  pause {m.PauseLeft:0.0} s" : string.Empty;
                GUILayout.Label($"{ai.name}: {EnemyAi.Label(m.State)}   x {ai.transform.position.x:0.0} " +
                                $"(patrol {ai.PatrolMinX:0.#}–{ai.PatrolMaxX:0.#})   |dx| {dx:0.0}   {sees}{pause}", _style);
            }
            GUILayout.EndArea();
        }
#endif
    }
}
