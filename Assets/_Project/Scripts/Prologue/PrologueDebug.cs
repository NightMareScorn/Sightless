using UnityEngine;
using UnityEngine.InputSystem;

namespace Sightless.Prologue
{
    /// <summary>
    /// Prologue debug (LD-01 spec I; Editor and Development builds only): Ctrl + 1…8 starts that beat with the earlier ones
    /// done, and a small readout shows the beat, what it waits for and the walls. Not tested (spec K).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PrologueDebug : MonoBehaviour
    {
        [SerializeField] private PrologueDirector director;
        [SerializeField] private bool showReadout = true;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private GUIStyle _style;

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null || director == null || !kb.ctrlKey.isPressed) return;
            for (int i = 1; i <= 8; i++)
                if (kb[(UnityEngine.InputSystem.Key)((int)UnityEngine.InputSystem.Key.Digit1 + i - 1)].wasPressedThisFrame)
                {
                    Debug.Log($"[Prologue] debug: jump to beat {i}.", this);
                    director.JumpTo(i);
                }
        }

        private void OnGUI()
        {
            if (!showReadout || director == null || director.Model == null) return;
            _style ??= new GUIStyle(GUI.skin.label) { fontSize = 12, normal = { textColor = Color.white } };
            PrologueBeatModel m = director.Model;
            string walls = m.LockedArena.HasValue ? $"locked ({m.LockedArena.Value})" : "open";
            string text = $"Prologue beat {m.Beat}{(m.IsFinished ? " (done)" : "")}\nwaiting: {m.Waiting}\nwalls: {walls}" +
                          $"{(director.HoldsCombos ? "\ncombos held" : "")}\nCtrl+1…8: jump to a beat";
            GUI.Box(new Rect(8, 8, 260, 78), GUIContent.none);
            GUI.Label(new Rect(14, 10, 250, 76), text, _style);
        }
#endif
    }
}
