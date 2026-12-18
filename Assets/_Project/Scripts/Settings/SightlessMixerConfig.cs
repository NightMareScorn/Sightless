using UnityEngine;
using UnityEngine.Audio;

namespace Sightless.Settings
{
    /// <summary>
    /// Points at the game's AudioMixer and its groups (DEV-11). Asset: <c>Assets/_Project/Resources/SightlessMixerConfig.asset</c>
    /// (made by the Editor tool <c>Sightless/Audio/Set Up Mixer</c>). It sits in a Resources folder so sources made at run time
    /// (scheduler voices, blips, the Teapot, menus) can find their group without a scene reference, see <see cref="AudioRoutes"/>.
    /// </summary>
    public sealed class SightlessMixerConfig : ScriptableObject
    {
        /// <summary>Resources path (no extension).</summary>
        public const string RESOURCE_PATH = "SightlessMixerConfig";

        [SerializeField] private AudioMixer mixer;
        [SerializeField] private AudioMixerGroup master;
        [SerializeField] private AudioMixerGroup music;
        [SerializeField] private AudioMixerGroup ambience;
        [SerializeField] private AudioMixerGroup textSounds;
        [SerializeField] private AudioMixerGroup combat;
        [SerializeField] private AudioMixerGroup tells;
        [SerializeField] private AudioMixerGroup effects;

        /// <summary>The mixer.</summary>
        public AudioMixer Mixer => mixer;

        /// <summary>The group of <paramref name="group"/>.</summary>
        public AudioMixerGroup Group(VolumeGroup group)
        {
            switch (group)
            {
                case VolumeGroup.Music: return music;
                case VolumeGroup.Ambience: return ambience;
                case VolumeGroup.TextSounds: return textSounds;
                case VolumeGroup.Combat: return combat;
                default: return master;
            }
        }

        /// <summary>Combat child for attack tells and the hit sound: never low-passed by the hit muffle (AUD-04). Combat when missing.</summary>
        public AudioMixerGroup Tells => tells != null ? tells : combat;

        /// <summary>Combat child for every other combat sound: low-passed by the hit muffle (AUD-04). Combat when missing.</summary>
        public AudioMixerGroup Effects => effects != null ? effects : combat;

        /// <summary>Sets the two Combat children (Editor tool, tests).</summary>
        public void SetCombatChildren(AudioMixerGroup tellsGroup, AudioMixerGroup effectsGroup)
        {
            tells = tellsGroup;
            effects = effectsGroup;
        }

        /// <summary>Fills the config (Editor tool, tests).</summary>
        public void Set(AudioMixer mixerAsset, AudioMixerGroup masterGroup, AudioMixerGroup musicGroup,
            AudioMixerGroup ambienceGroup, AudioMixerGroup textSoundsGroup, AudioMixerGroup combatGroup)
        {
            mixer = mixerAsset;
            master = masterGroup;
            music = musicGroup;
            ambience = ambienceGroup;
            textSounds = textSoundsGroup;
            combat = combatGroup;
        }
    }

    /// <summary>
    /// The mixer group each kind of sound belongs to (DEV-11): Combat for the volume bar, with Tells (attack tells and the hit sound) and Effects (feedback, player sounds, presence and world cues) under it;
    /// Ambience for loops; TextSounds for dialogue blips; Music; Master for the UI and the calibration. Sources made at run
    /// time use these when they have no group of their own. Null when the config asset is missing (the source then plays
    /// outside the mixer).
    /// </summary>
    public static class AudioRoutes
    {
        private static SightlessMixerConfig _config;

        /// <summary>The config asset, or null.</summary>
        public static SightlessMixerConfig Config
        {
            get
            {
                if (_config == null) _config = Resources.Load<SightlessMixerConfig>(SightlessMixerConfig.RESOURCE_PATH);
                return _config;
            }
        }

        /// <summary>Master: UI and calibration sounds.</summary>
        public static AudioMixerGroup Master => Of(VolumeGroup.Master);
        /// <summary>Music.</summary>
        public static AudioMixerGroup Music => Of(VolumeGroup.Music);
        /// <summary>Ambience loops.</summary>
        public static AudioMixerGroup Ambience => Of(VolumeGroup.Ambience);
        /// <summary>Dialogue blips.</summary>
        public static AudioMixerGroup TextSounds => Of(VolumeGroup.TextSounds);
        /// <summary>Combat itself (the volume bar). Sources use <see cref="Tells"/> or <see cref="Effects"/>.</summary>
        public static AudioMixerGroup Combat => Of(VolumeGroup.Combat);
        /// <summary>Attack tells and the hit sound (never muffled).</summary>
        public static AudioMixerGroup Tells => Config != null ? Config.Tells : null;
        /// <summary>Presence, result, player and world cues (muffled by a hit): where a Combat source goes by default.</summary>
        public static AudioMixerGroup Effects => Config != null ? Config.Effects : null;

        /// <summary>The group of <paramref name="group"/>, or null without a config.</summary>
        public static AudioMixerGroup Of(VolumeGroup group) => Config != null ? Config.Group(group) : null;
    }
}
