using UnityEngine;

namespace Sightless.Audio
{
    /// <summary>
    /// Combat sound tuning: GDD 3.3 spatial rules for enemy cues and the GDD 3.5 result sounds.
    /// Asset: Assets/_Project/Data/Attacks/CombatAudioConfig.asset.
    /// </summary>
    [CreateAssetMenu(menuName = "Sightless/Audio/Combat Audio Config", fileName = "CombatAudioConfig")]
    public sealed class CombatAudioConfig : ScriptableObject
    {
        [Header("Enemy cues (GDD 3.3)")]
        [SerializeField] private SpatialAudioSettings spatial = SpatialAudioSettings.GddDefault;

        [Tooltip("Swap left and right for every enemy cue (the calibration fix of GDD 3.4 step 1, until AudioCalibration exists).")]
        [SerializeField] private bool swapStereo;

        [Header("Result sounds (GDD 3.5)")]
        [Tooltip("Perfect: bright clang + 0.4 s ring + sparks.")]
        [SerializeField] private AudioClip perfectClip;
        [Tooltip("Partial: dull, short, lower clack, no ring.")]
        [SerializeField] private AudioClip partialClip;
        [Tooltip("No attack: light sword swing, no impact.")]
        [SerializeField] private AudioClip whiffClip;
        [Tooltip("Early press while an attack is coming (Whiff that carries an attack): a short (~80 ms) tick, " +
                 "so it does not mask Tell 2. Falls back to the whiff clip when empty.")]
        [SerializeField] private AudioClip earlyWhiffClip;
        [Tooltip("Hit taken: flesh + low boom.")]
        [SerializeField] private AudioClip hitTakenClip;

        [SerializeField, Range(-24f, 6f)] private float perfectVolumeDb = 0f;
        [SerializeField, Range(-24f, 6f)] private float partialVolumeDb = -2f;
        [Tooltip("Player sounds are small and centred (GDD 3.3).")]
        [SerializeField, Range(-24f, 6f)] private float whiffVolumeDb = -8f;
        [Tooltip("Early whiff: about 10 dB under the plain whiff, because players often press early at " +
                 "+260…+400 ms before T, right on top of Tell 2 (T − 0.25 s).")]
        [SerializeField, Range(-40f, 6f)] private float earlyWhiffVolumeDb = -18f;
        [SerializeField, Range(-24f, 6f)] private float hitTakenVolumeDb = 0f;

        [Tooltip("Clash and hit sounds lean this fraction of the attack's pan toward the attacker, to confirm the side. " +
                 "Not in the GDD: 0 = always centred. The whiff is always centred (player sound).")]
        [SerializeField, Range(0f, 1f)] private float resultPanTowardAttack = 0.3f;

        [Header("Perfect streak (GDD 3.5)")]
        [Tooltip("Each consecutive Perfect is pitched up this many semitones. GDD 3.5: half a step (1 semitone).")]
        [SerializeField, Range(0f, 2f)] private float streakSemitoneStep = 1f;
        [Tooltip("The streak resets after this many seconds without a Perfect. GDD 3.5: 1 s.")]
        [SerializeField, Min(0f)] private float streakResetSeconds = 1f;
        [Tooltip("Cap on streak steps, so a long streak does not leave the clip's range. Not in the GDD.")]
        [SerializeField, Min(0)] private int streakMaxSteps = 7;

        /// <summary>GDD 3.3 spatial settings.</summary>
        public SpatialAudioSettings Spatial => spatial;
        /// <summary>True when left and right are swapped.</summary>
        public bool SwapStereo => swapStereo;
        /// <summary>Perfect clip.</summary>
        public AudioClip PerfectClip => perfectClip;
        /// <summary>Partial clip.</summary>
        public AudioClip PartialClip => partialClip;
        /// <summary>Whiff clip.</summary>
        public AudioClip WhiffClip => whiffClip;
        /// <summary>Early-whiff clip, or the whiff clip when none is assigned.</summary>
        public AudioClip EarlyWhiffClip => earlyWhiffClip != null ? earlyWhiffClip : whiffClip;
        /// <summary>Hit-taken clip.</summary>
        public AudioClip HitTakenClip => hitTakenClip;
        /// <summary>Perfect volume (dB).</summary>
        public float PerfectVolumeDb => perfectVolumeDb;
        /// <summary>Partial volume (dB).</summary>
        public float PartialVolumeDb => partialVolumeDb;
        /// <summary>Whiff volume (dB).</summary>
        public float WhiffVolumeDb => whiffVolumeDb;
        /// <summary>Early-whiff volume (dB).</summary>
        public float EarlyWhiffVolumeDb => earlyWhiffVolumeDb;
        /// <summary>Hit-taken volume (dB).</summary>
        public float HitTakenVolumeDb => hitTakenVolumeDb;
        /// <summary>Fraction of the attack pan used for result sounds.</summary>
        public float ResultPanTowardAttack => resultPanTowardAttack;
        /// <summary>Semitones per streak step.</summary>
        public float StreakSemitoneStep => streakSemitoneStep;
        /// <summary>Streak reset time (s).</summary>
        public float StreakResetSeconds => streakResetSeconds;
        /// <summary>Maximum streak steps.</summary>
        public int StreakMaxSteps => streakMaxSteps;
    }
}
