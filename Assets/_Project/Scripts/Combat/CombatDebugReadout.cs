using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Sightless.Combat
{
    /// <summary>
    /// Sandbox-only readout (DEV-05): logs every judgement with Δ in ms to the console and lists the
    /// last few on screen (IMGUI). F1 toggles "eyes closed", which blacks out the whole screen
    /// including the readout; the console keeps logging. Not the real HUD.
    /// </summary>
    public sealed class CombatDebugReadout : MonoBehaviour
    {
        [SerializeField] private CombatDirector combat;
        [SerializeField] private bool startEyesClosed;
        [SerializeField, Range(1, 20)] private int lines = 8;

        private readonly Queue<string> _history = new Queue<string>();
        private bool _eyesClosed;
        private GUIStyle _style;
        private GUIStyle _dimStyle;

        /// <summary>True while the screen is blacked out.</summary>
        public bool EyesClosed
        {
            get => _eyesClosed;
            set => _eyesClosed = value;
        }

        private void Awake() => _eyesClosed = startEyesClosed;

        private void OnEnable()
        {
            if (combat != null) combat.Judged += OnJudged;
        }

        private void OnDisable()
        {
            if (combat != null) combat.Judged -= OnJudged;
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.f1Key.wasPressedThisFrame) _eyesClosed = !_eyesClosed;
        }

        private void OnJudged(JudgementRecord r)
        {
            string line = r.ToString();
            Debug.Log($"[Combat] {line}");
            _history.Enqueue(line);
            while (_history.Count > lines) _history.Dequeue();
        }

        private void OnGUI()
        {
            _style ??= new GUIStyle(GUI.skin.label) { fontSize = 16, normal = { textColor = Color.white } };
            _dimStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 12, normal = { textColor = new Color(0.25f, 0.25f, 0.25f) } };

            if (_eyesClosed)
            {
                // Texture2D.blackTexture is transparent (alpha 0): tint the opaque white texture instead.
                Color previous = GUI.color;
                GUI.color = Color.black;
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = previous;
                GUI.Label(new Rect(8, Screen.height - 22, 400, 20), "eyes closed - F1 to open", _dimStyle);
                return;
            }

            GUILayout.BeginArea(new Rect(10, 10, 900, 40 + lines * 24));
            GUILayout.Label("DEV-05 Combat Sandbox   F1: close eyes   Δ > 0 = early, Δ < 0 = late", _style);
            foreach (string l in _history) GUILayout.Label(l, _style);
            GUILayout.EndArea();
        }
    }
}
