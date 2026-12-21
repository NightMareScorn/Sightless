using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sightless.Combat
{
    /// <summary>
    /// One enemy attack type (tech doc §2.3 "AttackSO"): which response is correct (GDD 2.3), the
    /// sound schedule of one attack (GDD 3.1: Tell 1 at T - lead, Tell 2 at T - 0.25 s), the tell
    /// clips (GDD 3.2) and the damage it deals (GDD 2.6) and its own result sounds (GDD 3.5).
    /// Stagger and damage windows belong to the enemy (EnemyCombatProfile), not to the attack.
    /// Assets: Assets/_Project/Data/Attacks/ (e.g. Attack_Saber.asset).
    /// </summary>
    [CreateAssetMenu(menuName = "Sightless/Combat/Attack Definition", fileName = "Attack_")]
    public sealed class AttackDefinition : ScriptableObject
    {
        /// <summary>The Tell 1 variants for a combo of <see cref="hits"/> hits (DEV-28: the ear counts the hits).</summary>
        [Serializable]
        public struct Tell1ForHits
        {
            /// <summary>Number of hits of the combo.</summary>
            [Min(1)] public int hits;
            /// <summary>Its Tell 1 variants (one is picked per combo).</summary>
            public AudioClip[] clips;
        }

        [Header("Identity")]
        [Tooltip("Name shown in logs, the replay hint and telemetry (\"Saber\", \"Spear\", ...).")]
        [SerializeField] private string attackName = "Saber";

        [Tooltip("The only response that blocks this attack. DEV-28: Parry for every ordinary attack (Saber, Spear, Darts); " +
                 "Dodge only for a boss's dangerous attack.")]
        [SerializeField] private CombatResponse correctResponse = CombatResponse.Parry;

        [Header("Sound schedule (GDD 3.1)")]
        [Tooltip("Tell 1 plays this many seconds before T (the start of Active). GDD 5.5: shrinks with progress, " +
                 "always >= 0.6 s (GDD 4.2); Listening Hall chart starts at 1.0 s.")]
        [SerializeField, Min(0.3f)] private float leadTimeSeconds = 1.0f;

        [Tooltip("Tell 2 (the swing) plays this many seconds before T. GDD 3.1: 0.25 s.")]
        [SerializeField, Min(0f)] private float tell2OffsetSeconds = 0.25f;

        [Tooltip("Tell 1 variants: weapon, side, distance. Saber: blade drawn from its sheath, left natural (GDD 3.2). " +
                 "One is picked per attack.")]
        [SerializeField] private AudioClip[] tell1Clips = Array.Empty<AudioClip>();

        [Tooltip("Tell 1 per number of hits of the combo (DEV-28): Saber = the draw + one blade tap per later hit, Spear = one " +
                 "spin per thrust, Darts = one jingle per throw. A count with no entry uses Tell 1 Clips. Every clip must end " +
                 "before Tell 2 of the first hit (lead − Tell 2 offset).")]
        [SerializeField] private Tell1ForHits[] tell1ByHits = Array.Empty<Tell1ForHits>();

        [Tooltip("Tell 2 variants: when it lands. Saber: low long whoosh, ~200-800 Hz, ~0.4 s (GDD 3.2). " +
                 "One is picked per attack.")]
        [SerializeField] private AudioClip[] tell2Clips = Array.Empty<AudioClip>();

        [Tooltip("Random pitch variation (fraction) per tell. GDD 3.2: ±3%; Darts must use 0 (pitch is information).")]
        [SerializeField, Range(0f, 0.1f)] private float pitchVariation = 0.03f;

        [Tooltip("Pitch factor of every tell of this attack, before the random variation (DEV-15: the Gatekeeper's Heavy plays " +
                 "the Saber's Tell 2 at 0.75). 1 = the clip as it is.")]
        [SerializeField, Range(0.25f, 2f)] private float basePitch = 1f;

        [Tooltip("Tell volume in dB before distance attenuation. Tells are never ducked (GDD 3.4).")]
        [SerializeField, Range(-24f, 6f)] private float tellVolumeDb = 0f;

        [Tooltip("Lowest low-pass cutoff the distance filter may reach for this attack's sounds (Hz). GDD 3.3: the " +
                 "filter must not swallow the tell. Darts 10000, Spear 5000 (Tell 2 at 2-4 kHz), Saber 2000 (the plain curve).")]
        [SerializeField, Range(0f, 22000f)] private float minTellLowPassHz = 2000f;

        [Header("Outcome")]
        [Tooltip("Damage to the player when it connects. GDD 2.6: normal attack 20, boss heavy 40.")]
        [SerializeField, Min(0)] private int damage = 20;

        [Tooltip("The response must face the attacker (GDD 2.3). DEV-28: true for every ordinary attack (a Parry faces it).")]
        [SerializeField] private bool requiresFacing = true;

        [Header("Reach (GDD 2.3, 5.6)")]
        [Tooltip("Front: lands on the side the enemy faces (Saber, Spear). Around Aim Point: thrown at where the " +
                 "player stood at Tell 1, spread around it (Darts). Out of reach (at the press, or at T if unanswered) = the attack misses.")]
        [SerializeField] private AttackReachShape reachShape = AttackReachShape.Front;
        [Tooltip("Front: reach in front of the enemy (u), plus both half bodies, |dx| centre to centre. Saber 2, Spear 3. " +
                 "Around Aim Point: spread ± around the aim point (u), plus the player's half body. Darts 1.5.")]
        [SerializeField, Min(0f)] private float reachUnits = 2f;
        [Tooltip("Thrown attacks only (Around Aim Point): farthest the player may be, straight line body centre to body " +
                 "centre, vertical included (u), for the enemy to start this attack; farther away it skips the turn. 0 = no " +
                 "limit. Darts 10 (DEV-25 E). A Front attack starts only with the player in its reach (DEV-25 D).")]
        [SerializeField, Min(0f)] private float maxRangeUnits = 0f;

        [Header("Result sounds of this attack (GDD 3.5; empty = the shared Parry sounds)")]
        [Tooltip("Played instead of the clang + ring + sparks on a Perfect (no streak pitch). " +
                 "Spear: the roll past the spear; Darts: three darts cut down. One variant is picked per Perfect.")]
        [SerializeField] private AudioClip[] perfectResultClips = Array.Empty<AudioClip>();
        [Tooltip("Played instead of the clack on a Partial. Spear: the roll; Darts: the darts knocked down.")]
        [SerializeField] private AudioClip[] partialResultClips = Array.Empty<AudioClip>();
        [Tooltip("Volume of this attack's own result sounds (dB).")]
        [SerializeField, Range(-24f, 6f)] private float resultVolumeDb = -4f;

        /// <summary>Attack name.</summary>
        public string AttackName => attackName;
        /// <summary>Correct response.</summary>
        public CombatResponse CorrectResponse => correctResponse;
        /// <summary>Seconds from Tell 1 to T.</summary>
        public float LeadTimeSeconds => leadTimeSeconds;
        /// <summary>Seconds from Tell 2 to T.</summary>
        public float Tell2OffsetSeconds => tell2OffsetSeconds;
        /// <summary>Tell 1 variants.</summary>
        public IReadOnlyList<AudioClip> Tell1Clips => tell1Clips;
        /// <summary>Tell 2 variants.</summary>
        public IReadOnlyList<AudioClip> Tell2Clips => tell2Clips;
        /// <summary>Tell 1 per number of hits (DEV-28).</summary>
        public IReadOnlyList<Tell1ForHits> Tell1ByHits => tell1ByHits;

        /// <summary>
        /// The Tell 1 variants of a combo of <paramref name="hits"/> hits (DEV-28): its own entry when there is one with clips,
        /// otherwise <see cref="Tell1Clips"/>.
        /// </summary>
        public IReadOnlyList<AudioClip> Tell1ClipsFor(int hits)
        {
            if (tell1ByHits != null)
                foreach (Tell1ForHits t in tell1ByHits)
                    if (t.hits == hits && t.clips != null && t.clips.Length > 0) return t.clips;
            return tell1Clips;
        }
        /// <summary>Pitch variation fraction (0.03 = ±3%).</summary>
        public float PitchVariation => pitchVariation;
        /// <summary>Pitch factor of the tells (1 = as recorded).</summary>
        public float BasePitch => basePitch;
        /// <summary>Tell volume (dB).</summary>
        public float TellVolumeDb => tellVolumeDb;
        /// <summary>Floor of the distance low-pass for this attack's sounds (Hz).</summary>
        public float MinTellLowPassHz => minTellLowPassHz;
        /// <summary>Damage on hit.</summary>
        public int Damage => damage;
        /// <summary>True when the response must face the attacker.</summary>
        public bool RequiresFacing => requiresFacing;
        /// <summary>How the reach is measured.</summary>
        public AttackReachShape ReachShape => reachShape;
        /// <summary>Reach (Front) or spread around the aim point (u).</summary>
        public float ReachUnits => reachUnits;
        /// <summary>Farthest straight-line player distance at which a thrown attack starts (u); 0 = no limit.</summary>
        public float MaxRangeUnits => maxRangeUnits;
        /// <summary>Perfect sounds of this attack; empty = the shared Parry sounds.</summary>
        public IReadOnlyList<AudioClip> PerfectResultClips => perfectResultClips;
        /// <summary>Partial sounds of this attack; empty = the shared Parry sounds.</summary>
        public IReadOnlyList<AudioClip> PartialResultClips => partialResultClips;
        /// <summary>Volume of this attack's own result sounds (dB).</summary>
        public float ResultVolumeDb => resultVolumeDb;

        /// <summary>The resolver's view of this attack.</summary>
        public AttackSpec ToSpec() => new AttackSpec(attackName, correctResponse, damage, requiresFacing);

        /// <summary>
        /// Pitch factor for one tell: 1 ± <paramref name="variation"/>, uniform. Exactly 1 when the variation is 0
        /// (Darts: pitch is information, GDD 3.2) and then no random number is drawn.
        /// </summary>
        public static float RandomPitch(float variation, System.Random rng)
        {
            if (variation <= 0f || rng == null) return 1f;
            return 1f + (float)(rng.NextDouble() * 2.0 - 1.0) * variation;
        }

        /// <summary>
        /// This attack's own result sounds for <paramref name="result"/>, or null when it uses the shared Parry
        /// sounds (no list for that result, or not a Perfect / Partial).
        /// </summary>
        public static IReadOnlyList<AudioClip> OwnResultClips(AttackDefinition attack, CombatResult result)
        {
            if (attack == null) return null;
            IReadOnlyList<AudioClip> clips = result == CombatResult.Perfect ? attack.perfectResultClips
                : result == CombatResult.Partial ? attack.partialResultClips
                : null;
            return clips != null && clips.Count > 0 ? clips : null;
        }

        private void OnValidate()
        {
            if (leadTimeSeconds <= tell2OffsetSeconds)
                Debug.LogWarning($"[AttackDefinition] {name}: lead time ({leadTimeSeconds:0.###} s) must be longer than " +
                                 $"the Tell 2 offset ({tell2OffsetSeconds:0.###} s), or Tell 1 plays after Tell 2.", this);
        }
    }
}
