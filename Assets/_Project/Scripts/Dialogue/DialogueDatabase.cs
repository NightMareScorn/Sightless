using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sightless.Dialogue
{
    /// <summary>
    /// Every dialogue line of the game, looked up by id (DEV-06 spec A), plus the speakers and the words variables are
    /// made of. One asset: Assets/_Project/Data/Dialogue/DialogueDatabase.asset, rebuilt from dialogue_mvp.csv by
    /// <c>Sightless → Import Dialogue</c> (the asset is kept, its lines replaced). No line text lives in code or scenes.
    /// </summary>
    [CreateAssetMenu(menuName = "Sightless/Dialogue/Dialogue Database", fileName = "DialogueDatabase")]
    public sealed class DialogueDatabase : ScriptableObject
    {
        [SerializeField] private List<DialogueLine> lines = new List<DialogueLine>();
        [SerializeField] private List<DialogueSpeaker> speakers = new List<DialogueSpeaker>();
        [SerializeField] private DialogueVocabulary vocabulary = new DialogueVocabulary();

        [NonSerialized] private Dictionary<string, DialogueLine> _byId;

        /// <summary>Every line, in table order.</summary>
        public IReadOnlyList<DialogueLine> Lines => lines;
        /// <summary>The speakers.</summary>
        public IReadOnlyList<DialogueSpeaker> Speakers => speakers;
        /// <summary>Words for {weapon}, {cue}, {side}.</summary>
        public DialogueVocabulary Vocabulary => vocabulary ?? (vocabulary = new DialogueVocabulary());

        /// <summary>The line with <paramref name="id"/>; false when there is none.</summary>
        public bool TryGet(string id, out DialogueLine line)
        {
            if (_byId == null) Rebuild();
            line = null;
            return id != null && _byId.TryGetValue(id, out line);
        }

        /// <summary>The line with <paramref name="id"/>, or null (logged as an error).</summary>
        public DialogueLine Get(string id)
        {
            if (TryGet(id, out DialogueLine line)) return line;
            Debug.LogError($"[Dialogue] no line '{id}' in {name}.", this);
            return null;
        }

        /// <summary>The speaker asset for <paramref name="id"/>, or null.</summary>
        public DialogueSpeaker Speaker(DialogueSpeakerId id)
        {
            foreach (DialogueSpeaker s in speakers)
                if (s != null && s.Id == id) return s;
            return null;
        }

        /// <summary>Replaces every line (the importer).</summary>
        public void SetLines(IEnumerable<DialogueLine> newLines)
        {
            lines = new List<DialogueLine>(newLines);
            _byId = null;
        }

        /// <summary>Replaces the speaker list (the importer).</summary>
        public void SetSpeakers(IEnumerable<DialogueSpeaker> newSpeakers) => speakers = new List<DialogueSpeaker>(newSpeakers);

        private void OnEnable() => _byId = null;
        private void OnValidate() => _byId = null;

        private void Rebuild()
        {
            _byId = new Dictionary<string, DialogueLine>(StringComparer.Ordinal);
            foreach (DialogueLine l in lines)
                if (l != null && !string.IsNullOrEmpty(l.Id)) _byId[l.Id] = l;
        }
    }
}
