using UnityEngine;
using UnityEngine.InputSystem;

namespace Sightless.Prologue
{
    /// <summary>
    /// Prologue debug (LD-01 spec I; Editor and Development builds only): Shift + 1…8 starts that beat with the earlier
    /// ones done, and a small readout under the HUD shows the beat, what it waits for and the walls. Not Ctrl + digit: in
    /// the Editor Ctrl + 1…9 open Editor windows (Ctrl + 7 the Profiler) before the game sees them (playtest 2). Shift is
    /// also Dodge: a jump needs the digit pressed while Shift is held, so a plain Shift still dodges.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PrologueDebug : MonoBehaviour
    {
        [SerializeField] private PrologueDirector director;
        [SerializeField] private bool showReadout = true;

        /// <summary>True when <paramref name="shiftHeld"/> and digit <paramref name="digit"/> (1…8) jumps to that beat.</summary>
        public static bool IsJump(bool shiftHeld, int digit) => shiftHeld && digit >= 1 && digit <= 8;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private GUIStyle _style;

        /// <summary>The HUD (640 × 360 reference) ends at y 32 (Tea row): the readout starts below it.</summary>
        private const float HUD_BOTTOM_FRACTION = 36f / 360f;
        private const float WIDTH = 280f, HEIGHT = 80f;

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null || director == null) return;
            bool shift = kb.shiftKey.isPressed;
            for (int i = 1; i <= 8; i++)
                if (IsJump(shift, i)
                    && kb[(UnityEngine.InputSystem.Key)((int)UnityEngine.InputSystem.Key.Digit1 + i - 1)].wasPressedThisFrame)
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
                          $"{(director.HoldsCombos ? "\ncombos held" : "")}\nShift+1…8: jump to a beat";
            float top = Mathf.Round(Screen.height * HUD_BOTTOM_FRACTION) + 8f;
            GUI.Box(new Rect(8, top, WIDTH, HEIGHT), GUIContent.none);
            GUI.Label(new Rect(14, top + 2, WIDTH - 10, HEIGHT - 2), text, _style);
        }
#endif
    }
}
