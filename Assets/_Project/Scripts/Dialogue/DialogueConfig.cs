using System;
using UnityEngine;

namespace Sightless.Dialogue
{
    /// <summary>
    /// Dialogue timing and blip tuning as plain values for the pure logic (GDD 3.6; DEV-06 spec B, C). Defaults are the
    /// spec's numbers.
    /// </summary>
    [Serializable]
    public struct DialogueSettings
    {
        [Tooltip("Typing speed, characters per second (spaces and punctuation included). GDD 3.6: 40.")]
        [Min(1f)] public float charactersPerSecond;
        [Tooltip("One blip every this many counted characters (letters and digits). GDD 3.6: 2.")]
        [Min(1)] public int charactersPerBlip;
        [Tooltip("Blip pitch = the speaker's base pitch × (1 ± this), random. GDD 3.6: 0.05.")]
        [Range(0f, 0.5f)] public float blipPitchVariation;
        [Tooltip("Hold E this long to skip the lines already read (GDD 6.4), s. 1.0.")]
        [Min(0.1f)] public float skipHoldSeconds;
        [Tooltip("TEACH moves on this long after the line is complete, s. 1.2.")]
        [Min(0f)] public float teachAdvanceSeconds;
        [Tooltip("A CALL is shown this long, s. 1.0.")]
        [Min(0.1f)] public float callSeconds;
        [Tooltip("A TALK that does not lock closes by itself this long after it is complete, s. 2.5.")]
        [Min(0f)] public float talkAutoCloseSeconds;

        /// <summary>The spec's values.</summary>
        public static DialogueSettings Default => new DialogueSettings
        {
            charactersPerSecond = 40f,
            charactersPerBlip = 2,
            blipPitchVariation = 0.05f,
            skipHoldSeconds = 1.0f,
            teachAdvanceSeconds = 1.2f,
            callSeconds = 1.0f,
            talkAutoCloseSeconds = 2.5f,
        };
    }

    /// <summary>
    /// Dialogue tuning (DEV-06). Asset: Assets/_Project/Data/Config/DialogueConfig.asset. Re-read every frame, so it can be
    /// tuned in Play mode. "Text sounds" is the shared blip volume until the Settings slider exists (later task).
    /// </summary>
    [CreateAssetMenu(menuName = "Sightless/Dialogue/Dialogue Config", fileName = "DialogueConfig")]
    public sealed class DialogueConfig : ScriptableObject
    {
        [SerializeField] private DialogueSettings settings = DialogueSettings.Default;
        [Tooltip("\"Text sounds\" volume (GDD 3.4 group: player / text sounds), multiplied by the speaker's volume. 0.2 " +
                 "set by ear after playtest: higher levels covered the tells (text sounds are priority 4). Settings slider: DEV-11.")]
        [SerializeField, Range(0f, 1f)] private float textSoundsVolume = DEFAULT_TEXT_SOUNDS_VOLUME;

        /// <summary>Default "Text sounds" volume (DEV-06 playtests 10/12: 1.0 → 0.5 → 0.3 → 0.2, set by ear).</summary>
        public const float DEFAULT_TEXT_SOUNDS_VOLUME = 0.2f;

        /// <summary>Timing and blip values.</summary>
        public DialogueSettings Settings => settings;
        /// <summary>The shared blip volume, 0..1.</summary>
        public float TextSoundsVolume => textSoundsVolume;
    }
}
