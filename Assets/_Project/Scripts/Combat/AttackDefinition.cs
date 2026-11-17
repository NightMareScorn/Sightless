using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sightless.Combat
{
    /// <summary>
    /// One enemy attack type (tech doc §2.3 "AttackSO"): which response is correct (GDD 2.3), the
    /// sound schedule of one attack (GDD 3.1: Tell 1 at T - lead, Tell 2 at T - 0.25 s), the tell
    /// clips (GDD 3.2) and what happens on Perfect / Hit (GDD 2.4, 2.6).
    /// Assets: Assets/_Project/Data/Attacks/ (e.g. Attack_Saber.asset).
    /// </summary>
    [CreateAssetMenu(menuName = "Sightless/Combat/Attack Definition", fileName = "Attack_")]
    public sealed class AttackDefinition : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Name shown in logs, the replay hint and telemetry (\"Saber\", \"Spear\", ...).")]
        [SerializeField] private string attackName = "Saber";

        [Tooltip("The only response that blocks this attack. GDD 2.3: Saber/Hound = Parry, Spear = Dodge, Darts = Strike.")]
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

        [Tooltip("Tell 2 variants: when it lands. Saber: low long whoosh, ~200-800 Hz, ~0.4 s (GDD 3.2). " +
                 "One is picked per attack.")]
        [SerializeField] private AudioClip[] tell2Clips = Array.Empty<AudioClip>();

        [Tooltip("Random pitch variation (fraction) per tell. GDD 3.2: ±3%; Darts must use 0 (pitch is information).")]
        [SerializeField, Range(0f, 0.1f)] private float pitchVariation = 0.03f;

        [Tooltip("Tell volume in dB before distance attenuation. Tells are never ducked (GDD 3.4).")]
        [SerializeField, Range(-24f, 6f)] private float tellVolumeDb = 0f;

        [Header("Outcome")]
        [Tooltip("Damage to the player when it connects. GDD 2.6: normal attack 20, boss heavy 40.")]
        [SerializeField, Min(0)] private int damage = 20;

        [Tooltip("Enemy stagger after a Perfect (s). GDD 2.4: 0.6.")]
        [SerializeField, Min(0f)] private float staggerSeconds = 0.6f;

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
        /// <summary>Pitch variation fraction (0.03 = ±3%).</summary>
        public float PitchVariation => pitchVariation;
        /// <summary>Tell volume (dB).</summary>
        public float TellVolumeDb => tellVolumeDb;
        /// <summary>Damage on hit.</summary>
        public int Damage => damage;
        /// <summary>Stagger duration after a Perfect (s).</summary>
        public float StaggerSeconds => staggerSeconds;

        /// <summary>The resolver's view of this attack.</summary>
        public AttackSpec ToSpec() => new AttackSpec(attackName, correctResponse, damage);

        private void OnValidate()
        {
            if (leadTimeSeconds <= tell2OffsetSeconds)
                Debug.LogWarning($"[AttackDefinition] {name}: lead time ({leadTimeSeconds:0.###} s) must be longer than " +
                                 $"the Tell 2 offset ({tell2OffsetSeconds:0.###} s), or Tell 1 plays after Tell 2.", this);
        }
    }
}
