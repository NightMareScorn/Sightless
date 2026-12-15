using System.Text;
using Sightless.Player;
using UnityEngine;

namespace Sightless.World
{
    /// <summary>
    /// Dream Loop Sandbox readout (DEV-14 spec F): times woken, Shrines touched, each door, each teapot, Tea now / max. Drawn
    /// in the Editor only: in a player build this component draws nothing.
    /// </summary>
    public sealed class DreamLoopReadout : MonoBehaviour
    {
        [SerializeField] private DreamLoop loop;
        [SerializeField] private PlayerHealth health;
        [SerializeField] private ShortcutDoor[] doors = new ShortcutDoor[0];
        [SerializeField] private Teapot[] teapots = new Teapot[0];
        [SerializeField, Min(8)] private int fontSize = 14;
        [Tooltip("Below the HUD (px from the top).")]
        [SerializeField, Min(0)] private int top = 90;

        /// <summary>The readout lines as text (also for tests).</summary>
        public string Text()
        {
            var sb = new StringBuilder();
            DreamLoopState s = loop != null ? loop.State : null;
            sb.Append("Woken: ").Append(s != null ? s.WakeCount : 0).AppendLine();
            sb.Append("Shrines touched: ");
            if (s != null && loop != null)
            {
                bool first = true;
                foreach (Shrine shrine in loop.Shrines)
                {
                    if (shrine == null || !s.IsShrineTouched(shrine.Id)) continue;
                    if (!first) sb.Append(", ");
                    sb.Append(shrine.DisplayName);
                    first = false;
                }
            }
            sb.AppendLine();
            foreach (ShortcutDoor d in doors)
                if (d != null) sb.Append("Door ").Append(d.Id).Append(": ").Append(d.IsOpen ? "open" : "closed").AppendLine();
            foreach (Teapot t in teapots)
                if (t != null) sb.Append("Teapot ").Append(t.Id).Append(": ").Append(t.IsTaken ? "taken" : "not taken").AppendLine();
            if (health != null && health.Model != null)
                sb.Append("Tea: ").Append(health.Model.TeaCharges).Append(" / ").Append(health.Model.MaxTeaCharges);
            return sb.ToString();
        }

#if UNITY_EDITOR
        private GUIStyle _style;

        private void OnGUI()
        {
            _style ??= new GUIStyle(GUI.skin.label) { fontSize = fontSize, normal = { textColor = Color.white } };
            GUILayout.BeginArea(new Rect(10, top, 900, 12 * (fontSize + 8)));
            GUILayout.Label("DEV-14 Dream Loop Sandbox   E: Shrine   F5: -20 HP   F6: full HP + Tea   F7: Tea 0", _style);
            GUILayout.Label(Text(), _style);
            GUILayout.EndArea();
        }
#endif
    }
}
