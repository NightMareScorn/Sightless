using System.Collections.Generic;
using UnityEngine;

namespace Sightless.Dialogue
{
    /// <summary>
    /// A speaker's name and voice (DEV-06 spec A). Assets in Assets/_Project/Data/Dialogue/Speakers/: Elder ("Elder", the
    /// Master's blips at × 0.8, GDD 3.6: 20 % lower), Master ("Master", × 1.0), System (no name, no blip, decided 10/12).
    /// </summary>
    [CreateAssetMenu(menuName = "Sightless/Dialogue/Speaker", fileName = "Speaker")]
    public sealed class DialogueSpeaker : ScriptableObject
    {
        [SerializeField] private DialogueSpeakerId id;
        [Tooltip("Shown at the top left of the box. Empty: no name (System).")]
        [SerializeField] private string displayName = string.Empty;
        [Tooltip("Blip variants (a / b), never the same one twice in a row. Empty: no blip (System).")]
        [SerializeField] private List<AudioClip> blipClips = new List<AudioClip>();
        [Tooltip("Base pitch of the blips; each blip varies ± DialogueConfig's variation around it.")]
        [SerializeField, Range(0.25f, 2f)] private float basePitch = 1f;
        [Tooltip("This speaker's blip volume, multiplied by \"Text sounds\".")]
        [SerializeField, Range(0f, 1f)] private float volume = 1f;

        /// <summary>Which speaker this is.</summary>
        public DialogueSpeakerId Id => id;
        /// <summary>Name shown in the box (may be empty).</summary>
        public string DisplayName => displayName ?? string.Empty;
        /// <summary>Blip variants (may be empty).</summary>
        public IReadOnlyList<AudioClip> BlipClips => blipClips;
        /// <summary>True when this speaker has blips.</summary>
        public bool HasBlips => blipClips != null && blipClips.Count > 0;
        /// <summary>Base blip pitch.</summary>
        public float BasePitch => basePitch;
        /// <summary>Blip volume, 0..1.</summary>
        public float Volume => volume;

        /// <summary>Sets every value (the importer, for a new asset; tests).</summary>
        public void Configure(DialogueSpeakerId speakerId, string name, IEnumerable<AudioClip> clips, float pitch, float vol)
        {
            id = speakerId;
            displayName = name ?? string.Empty;
            blipClips = clips != null ? new List<AudioClip>(clips) : new List<AudioClip>();
            basePitch = pitch;
            volume = vol;
        }
    }
}
