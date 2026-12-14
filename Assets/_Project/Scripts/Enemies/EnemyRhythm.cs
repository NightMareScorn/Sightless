using UnityEngine;

namespace Sightless.Enemies
{
    /// <summary>
    /// When a standing enemy attacks: combos of a varying number of hits, repeated on an interval (DEV-28, GDD 3.2 and 5.6).
    /// All times are between Active starts (T). Each combo draws its number of hits (<see cref="HitCountPicker"/>): from a
    /// fixed pattern when one is set, otherwise at random in [min, max], never the same number three times in a row.
    /// The hits of a combo are <see cref="HitGapSeconds"/> apart (T to T). The combo has one Tell 1 (which tells how many
    /// hits come); every hit has its own Tell 2 (<see cref="ComboPlanner"/>).
    /// Saber Bandit 1–3 hits 0.5 s apart, Spearman 1–2 thrusts 0.6 s, Dart Thrower 1–3 throws 0.6 s.
    /// Assets: Assets/_Project/Data/Attacks/Rhythm_*.asset (the Prologue has its own, Rhythm_Prologue_*).
    /// </summary>
    [CreateAssetMenu(menuName = "Sightless/Enemies/Enemy Rhythm", fileName = "Rhythm_")]
    public sealed class EnemyRhythm : ScriptableObject
    {
        [Tooltip("Seconds from scene start to the first slash's Active start (plus each enemy's phase offset).")]
        [SerializeField, Min(0f)] private float firstActiveDelaySeconds = 2f;

        [Header("Hits per combo (DEV-28)")]
        [Tooltip("Fewest hits of a combo (random pick). Saber 1, Spear 1, Darts 1.")]
        [SerializeField, Min(1)] private int minHits = 1;

        [Tooltip("Most hits of a combo (random pick). Saber 3, Spear 2, Darts 3. Never the same number 3 combos in a row.")]
        [SerializeField, Min(1)] private int maxHits = 1;

        [Tooltip("Fixed sequence of hits per combo, repeated (e.g. 1, 2 = alternate). Empty = the random pick in [min, max].")]
        [SerializeField] private int[] hitPattern = new int[0];

        [Tooltip("Seconds between consecutive hits of one combo, T to T. Saber 0.5, Spear 0.6, Darts 0.6.")]
        [SerializeField, Min(0.05f)] private float hitGapSeconds = 0.5f;

        [Tooltip("Seconds from the last slash of a combo to the first slash of the next combo.")]
        [SerializeField, Min(0.5f)] private float comboIntervalSeconds = 4f;

        [Tooltip("How far ahead of Tell 1 a slash is planned and its cues handed to PlayScheduled (s).")]
        [SerializeField, Range(0.02f, 0.5f)] private float scheduleAheadSeconds = 0.1f;

        /// <summary>Delay to the first Active start (s).</summary>
        public float FirstActiveDelaySeconds => firstActiveDelaySeconds;
        /// <summary>Fewest hits of the random pick.</summary>
        public int MinHits => Mathf.Max(1, minHits);
        /// <summary>Most hits of the random pick.</summary>
        public int MaxHits => Mathf.Max(MinHits, maxHits);
        /// <summary>The fixed pattern (empty = random).</summary>
        public int[] HitPattern => hitPattern ?? new int[0];
        /// <summary>T to T between the hits of one combo (s), at least 0.05.</summary>
        public float HitGapSeconds => Mathf.Max(0.05f, hitGapSeconds);
        /// <summary>Last slash to next combo (s).</summary>
        public float ComboIntervalSeconds => comboIntervalSeconds;
        /// <summary>Planning lookahead (s).</summary>
        public float ScheduleAheadSeconds => scheduleAheadSeconds;

        /// <summary>A new picker of hits per combo for one enemy (<paramref name="seed"/>: <see cref="HitCountPicker.StableSeed"/> of its name).</summary>
        public HitCountPicker CreatePicker(int seed) => new HitCountPicker(MinHits, MaxHits, HitPattern, seed);

        private void OnValidate()
        {
            if (maxHits < minHits)
                Debug.LogWarning($"[EnemyRhythm] {name}: max hits ({maxHits}) is below min hits ({minHits}); min is used.", this);
        }
    }
}
