using System;
using UnityEngine;

namespace Sightless.Dialogue
{
    /// <summary>
    /// One row of <c>dialogue_mvp.csv</c> as the game uses it (DEV-06 spec A). The <c>trigger</c> and <c>notes</c>
    /// columns are for level builders and are not kept. Text may hold <c>{weapon}</c>, <c>{side}</c>, <c>{cue}</c>,
    /// filled by <see cref="DialogueVariables"/>.
    /// </summary>
    [Serializable]
    public sealed class DialogueLine
    {
        [SerializeField] private string id;
        [SerializeField] private DialogueSpeakerId speaker;
        [SerializeField] private DialogueMode mode;
        [SerializeField, TextArea] private string text;
        [SerializeField] private bool locksControls;
        [SerializeField] private DialogueHint hint;
        [SerializeField] private string[] choiceLabels = Array.Empty<string>();

        private DialogueLine()
        {
        } // serialization

        /// <summary>Creates a line.</summary>
        public DialogueLine(string id, DialogueSpeakerId speaker, DialogueMode mode, string text, bool locksControls,
            DialogueHint hint = default, string[] choiceLabels = null)
        {
            this.id = id ?? string.Empty;
            this.speaker = speaker;
            this.mode = mode;
            this.text = text ?? string.Empty;
            this.locksControls = locksControls;
            this.hint = hint;
            this.choiceLabels = choiceLabels ?? Array.Empty<string>();
        }

        /// <summary>The fixed id, e.g. "P2-03".</summary>
        public string Id => id;
        /// <summary>Who speaks.</summary>
        public DialogueSpeakerId Speaker => speaker;
        /// <summary>How it is shown.</summary>
        public DialogueMode Mode => mode;
        /// <summary>The text, variables not filled.</summary>
        public string Text => text;
        /// <summary><c>lock = yes</c>: the sequence holding this line locks the controls until it ends (spec C).</summary>
        public bool LocksControls => locksControls;
        /// <summary>The key hint, or the default (none).</summary>
        public DialogueHint Hint => hint;
        /// <summary>CHOICE button labels (two, or none when the caller answers, e.g. S1-01).</summary>
        public string[] ChoiceLabels => choiceLabels ?? Array.Empty<string>();

        /// <summary>A copy with <paramref name="newText"/> (variables filled) and everything else kept.</summary>
        public DialogueLine WithText(string newText) =>
            new DialogueLine(id, speaker, mode, newText, locksControls, hint, choiceLabels);

        /// <summary>A copy shown as <paramref name="newMode"/> without a lock (a hint repeating a line as TALK, Q5).</summary>
        public DialogueLine AsUnlocked(DialogueMode newMode) =>
            new DialogueLine(id, speaker, newMode, text, false, hint, choiceLabels);

        /// <inheritdoc />
        public override string ToString() => $"{id} {speaker} {mode}: {text}";
    }
}
