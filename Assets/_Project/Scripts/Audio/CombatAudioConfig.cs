using System;
using System.Collections.Generic;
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
        [Tooltip("Perfect, layer 1 of 3: the bright clang of two blades. One variant is picked per Perfect.")]
        [SerializeField] private AudioClip[] perfectTransients = Array.Empty<AudioClip>();
        [Tooltip("Perfect, layer 2 of 3: the ~0.4 s ring. Only Perfect rings, so this is what tells it from Partial.")]
        [SerializeField] private AudioClip[] perfectRings = Array.Empty<AudioClip>();
        [Tooltip("Perfect, layer 3 of 3: small crackle of sparks.")]
        [SerializeField] private AudioClip perfectSparks;
        [Tooltip("The ring starts this long after the clang, so the clang leads (s).")]
        [SerializeField, Range(0f, 0.05f)] private float perfectRingDelaySeconds = 0.003f;
        [Tooltip("The sparks start this long after the clang (s).")]
        [SerializeField, Range(0f, 0.1f)] private float perfectSparksDelaySeconds = 0.02f;
        [Tooltip("Partial: dull, short, lower clack, no ring. One variant is picked per Partial.")]
        [SerializeField] private AudioClip[] partialClips = Array.Empty<AudioClip>();
        [Tooltip("No attack: light sword swing, no impact. One variant is picked per swing.")]
        [SerializeField] private AudioClip[] whiffClips = Array.Empty<AudioClip>();
        [Tooltip("Early press while an attack is coming (Whiff that carries an attack): a short (~80 ms) tick, " +
                 "so it does not mask Tell 2. Falls back to the whiff clip when empty.")]
        [SerializeField] private AudioClip earlyWhiffClip;
        [Tooltip("Hit taken: flesh + low boom (tracker: sfx_hit_a / b). One variant is picked per hit, never the same twice in a row.")]
        [SerializeField] private AudioClip[] hitTakenClips = Array.Empty<AudioClip>();
        [Tooltip("An enemy's Stagger starts: its own stagger, panned to the enemy (GDD 3.5). No \"boong\". " +
                 "One variant is picked per Stagger, never the same twice in a row.")]
        [SerializeField] private AudioClip[] staggerClips = Array.Empty<AudioClip>();

        [Tooltip("A player Strike that hurts an enemy (ordinary enemies: every Strike; GDD v2.2). Placeholder until AUD-04 (tracker A105). " +
                 "Panned to the enemy. One variant is picked per hit.")]
        [SerializeField] private AudioClip[] strikeConnectClips = Array.Empty<AudioClip>();
        [Tooltip("A player Strike that an enemy guards (outside its windows, only when its profile guards there: the boss rule), 0 damage. Placeholder until " +
                 "AUD-04 (tracker A106). Panned to the enemy.")]
        [SerializeField] private AudioClip[] strikeGuardedClips = Array.Empty<AudioClip>();
        [SerializeField, Range(-24f, 6f)] private float strikeConnectVolumeDb = -2f;
        [SerializeField, Range(-24f, 6f)] private float strikeGuardedVolumeDb = 0f;

        [Tooltip("Volume of all three Perfect layers. The AUD-02 files are levelled against each other, so result " +
                 "sounds and tells can share one value; about -4 dB leaves room for Tell 2 and the clang, which " +
                 "both peak at the moment the attack lands.")]
        [SerializeField, Range(-24f, 6f)] private float perfectVolumeDb = 0f;
        [SerializeField, Range(-24f, 6f)] private float partialVolumeDb = -2f;
        [Tooltip("Player sounds are small and centred (GDD 3.3).")]
        [SerializeField, Range(-24f, 6f)] private float whiffVolumeDb = -8f;
        [Tooltip("Early whiff: about 10 dB under the plain whiff, because players often press early at " +
                 "+260…+400 ms before T, right on top of Tell 2 (T − 0.25 s).")]
        [SerializeField, Range(-40f, 6f)] private float earlyWhiffVolumeDb = -18f;
        [SerializeField, Range(-24f, 6f)] private float hitTakenVolumeDb = 0f;
        [Tooltip("Stagger volume before distance attenuation (dB).")]
        [SerializeField, Range(-24f, 6f)] private float staggerVolumeDb = -4f;

        [Tooltip("Clash and hit sounds lean this fraction of the attack's pan toward the attacker, to confirm the side. " +
                 "Not in the GDD: 0 = always centred. The whiff is always centred (player sound).")]
        [SerializeField, Range(0f, 1f)] private float resultPanTowardAttack = 0.3f;

        [Header("Hit muffle (GDD 3.5)")]
        [Tooltip("A hit that hurts low-passes every sound but the attack tells and the hit sound for this long (s).")]
        [SerializeField, Range(0.05f, 1f)] private float muffleSeconds = 0.3f;
        [Tooltip("The cutoff falls to its muffled value in this time (s).")]
        [SerializeField, Range(0f, 0.2f)] private float muffleDropSeconds = 0.03f;
        [Tooltip("The cutoff returns to open over the last this much of the muffle (s).")]
        [SerializeField, Range(0f, 0.5f)] private float muffleReleaseSeconds = 0.1f;
        [Tooltip("Muffled cutoff (Hz).")]
        [SerializeField, Range(200f, 5000f)] private float muffleCutoffHz = 700f;

        [Header("Perfect streak (GDD 3.5)")]
        [Tooltip("Each consecutive Perfect is pitched up this many semitones. GDD 3.5: half a step (1 semitone).")]
        [SerializeField, Range(0f, 2f)] private float streakSemitoneStep = 1f;
        [Tooltip("The streak resets after this many seconds without a Perfect. GDD 3.5: 1 s.")]
        [SerializeField, Min(0f)] private float streakResetSeconds = 1f;
        [Tooltip("Cap on streak steps. 4 keeps the ring (1-2 kHz) below the Tell 2 band of the Spear (2-4 kHz). Not in the GDD.")]
        [SerializeField, Min(0)] private int streakMaxSteps = 4;

        /// <summary>GDD 3.3 spatial settings.</summary>
        public SpatialAudioSettings Spatial => spatial;
        /// <summary>True when left and right are swapped.</summary>
        public bool SwapStereo => swapStereo;
        /// <summary>Perfect layer 1: clang variants.</summary>
        public IReadOnlyList<AudioClip> PerfectTransients => perfectTransients;
        /// <summary>Perfect layer 2: ring variants.</summary>
        public IReadOnlyList<AudioClip> PerfectRings => perfectRings;
        /// <summary>Perfect layer 3: sparks.</summary>
        public AudioClip PerfectSparks => perfectSparks;
        /// <summary>Delay of the ring after the clang (s).</summary>
        public float PerfectRingDelaySeconds => perfectRingDelaySeconds;
        /// <summary>Delay of the sparks after the clang (s).</summary>
        public float PerfectSparksDelaySeconds => perfectSparksDelaySeconds;
        /// <summary>Partial variants.</summary>
        public IReadOnlyList<AudioClip> PartialClips => partialClips;
        /// <summary>Whiff variants.</summary>
        public IReadOnlyList<AudioClip> WhiffClips => whiffClips;
        /// <summary>Early-whiff clip, or the first whiff variant when none is assigned.</summary>
        public AudioClip EarlyWhiffClip =>
            earlyWhiffClip != null ? earlyWhiffClip : (whiffClips.Length > 0 ? whiffClips[0] : null);
        /// <summary>Hit-taken variants.</summary>
        public IReadOnlyList<AudioClip> HitTakenClips => hitTakenClips;
        /// <summary>Strike-landed variants (A105).</summary>
        public IReadOnlyList<AudioClip> StrikeConnectClips => strikeConnectClips;
        /// <summary>Strike-guarded variants (A106).</summary>
        public IReadOnlyList<AudioClip> StrikeGuardedClips => strikeGuardedClips;
        /// <summary>Strike-landed volume (dB).</summary>
        public float StrikeConnectVolumeDb => strikeConnectVolumeDb;
        /// <summary>Strike-guarded volume (dB).</summary>
        public float StrikeGuardedVolumeDb => strikeGuardedVolumeDb;
        /// <summary>Stagger variants.</summary>
        public IReadOnlyList<AudioClip> StaggerClips => staggerClips;
        /// <summary>Stagger volume (dB).</summary>
        public float StaggerVolumeDb => staggerVolumeDb;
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
        /// <summary>The hit muffle of GDD 3.5 from these values.</summary>
        public HitMuffleSettings Muffle => new HitMuffleSettings
        {
            TotalSeconds = muffleSeconds, DropSeconds = muffleDropSeconds, ReleaseSeconds = Mathf.Min(muffleReleaseSeconds, muffleSeconds),
            MuffledHz = muffleCutoffHz, OpenHz = 22000f,
        };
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
