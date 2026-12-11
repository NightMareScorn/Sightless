using Sightless.Core;
using Sightless.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Sightless.Dialogue
{
    /// <summary>
    /// Draws the dialogue (DEV-06 spec C, E) on its own 640 × 360 overlay canvas: the box at the bottom (placeholder
    /// block, art later), the speaker's name at its top left (none for System), the typed text, the two CHOICE buttons
    /// (selected one framed in Gold), the CALL line without a box (outlined text; just above the box while the box is up,
    /// Q8), and the key icon right after the line that has one. A click on a CHOICE button answers it while the cursor is
    /// visible (Esc); no EventSystem, so Enter and the arrows stay dialogue keys. Colours from <see cref="HudPalette"/>.
    /// <para>
    /// With <c>systemRoot</c> / <c>systemText</c> assigned (the Prologue, LD-01 spec E beat 8), a System line is drawn
    /// as white text in the middle of the screen with no box and no name (the black screen is the level's). Without
    /// them, System lines stay in the box as before.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(200)]
    [DisallowMultipleComponent]
    public sealed class DialogueView : MonoBehaviour
    {
        [SerializeField] private DialogueRunner runner;
        [Tooltip("Optional: key icons.")]
        [OptionalReference]
        [SerializeField] private DialogueHints hints;

        [Header("Box")]
        [SerializeField] private GameObject box;
        [SerializeField] private Text nameText;
        [SerializeField] private Text bodyText;

        [Header("System lines (optional)")]
        [Tooltip("Optional: shown instead of the box for a System line (centred white text, no box, no name).")]
        [OptionalReference]
        [SerializeField] private GameObject systemRoot;
        [OptionalReference]
        [SerializeField] private Text systemText;

        [Header("CALL")]
        [SerializeField] private RectTransform callRoot;
        [SerializeField] private Text callText;
        [Tooltip("CALL y (pixels above the bottom) when no box is up, and when the box is up (just above it).")]
        [SerializeField] private Vector2 callY = new Vector2(30f, 80f);

        [Header("CHOICE")]
        [SerializeField] private RectTransform[] choiceButtons = new RectTransform[0];
        [SerializeField] private Image[] choiceFrames = new Image[0];
        [SerializeField] private Text[] choiceLabels = new Text[0];

        [Header("Key icon")]
        [SerializeField] private RectTransform icon;
        [SerializeField] private Text iconText;
        [Tooltip("Gap between the end of the line and the icon, pixels.")]
        [SerializeField, Min(0f)] private float iconGap = 4f;

        /// <summary>The key label drawn last, or empty (readout, tests).</summary>
        public string IconLabel { get; private set; } = string.Empty;
        /// <summary>The line the icon was drawn for last, or null.</summary>
        public DialogueLine IconLine { get; private set; }

        private void LateUpdate()
        {
            if (runner == null) return;
            double now = runner.Now;
            DialogueSequence s = runner.Sequence;
            DialogueLine line = s.Current;

            bool systemUp = line != null && systemRoot != null && line.Speaker == DialogueSpeakerId.System;
            if (systemRoot != null && systemRoot.activeSelf != systemUp) systemRoot.SetActive(systemUp);
            if (systemUp && systemText != null) systemText.text = s.VisibleText(now);

            bool boxUp = line != null && !systemUp;
            if (box != null && box.activeSelf != boxUp) box.SetActive(boxUp);
            if (boxUp)
            {
                string speaker = runner.SpeakerOf(line)?.DisplayName ?? string.Empty;
                if (nameText != null)
                {
                    nameText.text = speaker;
                    nameText.enabled = speaker.Length > 0;
                }
                if (bodyText != null) bodyText.text = s.VisibleText(now);
            }

            DrawChoices(s, now);
            DrawCall(boxUp);
            DrawIcon(s, now);
            HandleClick(s, now);
        }

        private void DrawChoices(DialogueSequence s, double now)
        {
            bool show = s.ShowsChoiceButtons(now);
            string[] labels = show ? s.Current.ChoiceLabels : null;
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                bool on = show && i < labels.Length;
                if (choiceButtons[i] != null && choiceButtons[i].gameObject.activeSelf != on)
                    choiceButtons[i].gameObject.SetActive(on);
                if (!on) continue;
                if (i < choiceLabels.Length && choiceLabels[i] != null) choiceLabels[i].text = labels[i];
                if (i < choiceFrames.Length && choiceFrames[i] != null)
                    choiceFrames[i].color = i == s.ChoiceIndex ? (Color)HudPalette.Gold : HudPalette.MistGrey;
            }
        }

        private void DrawCall(bool boxUp)
        {
            DialogueLine call = runner.Call.Current;
            bool on = call != null;
            if (callRoot != null)
            {
                if (callRoot.gameObject.activeSelf != on) callRoot.gameObject.SetActive(on);
                callRoot.anchoredPosition = new Vector2(callRoot.anchoredPosition.x, boxUp ? callY.y : callY.x);
            }
            if (on && callText != null) callText.text = call.Text;
        }

        private void DrawIcon(DialogueSequence s, double now)
        {
            DialogueLine target = null;
            Text text = null;
            if (s.Current != null && s.IsLineComplete(now) && hints != null && hints.ShowsIcon(s.Current))
            {
                target = s.Current;
                text = bodyText;
            }
            else if (runner.Call.Current != null && hints != null && hints.ShowsIcon(runner.Call.Current))
            {
                target = runner.Call.Current;
                text = callText;
            }

            IconLine = target;
            IconLabel = target != null ? hints.IconLabel(target.Hint.Action) : string.Empty;
            bool on = target != null && text != null && IconLabel.Length > 0;
            if (icon != null && icon.gameObject.activeSelf != on) icon.gameObject.SetActive(on);
            if (!on || icon == null) return;
            if (iconText != null) iconText.text = IconLabel;
            float width = iconText != null ? Mathf.Ceil(iconText.preferredWidth) + 6f : 16f;
            icon.sizeDelta = new Vector2(width, icon.sizeDelta.y);
            PlaceAfterText(text);
        }

        /// <summary>Puts the icon just right of the last character of <paramref name="text"/> (same parent space).</summary>
        private void PlaceAfterText(Text text)
        {
            RectTransform t = text.rectTransform;
            Vector2 end = EndOfText(text);
            Vector3 world = t.TransformPoint(end + new Vector2(iconGap, 0f));
            var parent = (RectTransform)icon.parent;
            Vector2 local = parent.InverseTransformPoint(world);
            icon.localPosition = new Vector3(Mathf.Round(local.x), Mathf.Round(local.y), 0f);
        }

        /// <summary>Local point (pivot space of the text) at the right edge of its last visible character, vertically centred.</summary>
        private static Vector2 EndOfText(Text text)
        {
            TextGenerator gen = text.cachedTextGenerator;
            float scale = Mathf.Max(0.0001f, text.pixelsPerUnit); // generator positions are in pixels
            if (gen != null && gen.characterCount > 0 && text.text.Length > 0)
            {
                int last = Mathf.Min(text.text.Length, gen.characterCount) - 1;
                UICharInfo c = gen.characters[last];
                float x = (c.cursorPos.x + c.charWidth) / scale;
                float lineHeight = text.fontSize;
                float y = c.cursorPos.y / scale - lineHeight * 0.5f;
                return new Vector2(x, y);
            }
            Rect r = text.rectTransform.rect;
            return new Vector2(r.xMin + Mathf.Min(text.preferredWidth, r.width), r.yMax - text.fontSize * 0.5f);
        }

        private void HandleClick(DialogueSequence s, double now)
        {
            if (!s.ShowsChoiceButtons(now) || Cursor.lockState == CursorLockMode.Locked) return;
            Mouse mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return;
            Vector2 p = mouse.position.ReadValue();
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                if (choiceButtons[i] == null || !choiceButtons[i].gameObject.activeInHierarchy) continue;
                if (!RectTransformUtility.RectangleContainsScreenPoint(choiceButtons[i], p, null)) continue;
                runner.Answer(i);
                return;
            }
        }
    }
}
