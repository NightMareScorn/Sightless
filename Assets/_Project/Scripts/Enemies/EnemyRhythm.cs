using UnityEngine;

namespace Sightless.Enemies
{
    /// <summary>
    /// When a standing enemy attacks: a combo of one or more slashes, repeated on a fixed interval.
    /// All times are between Active starts (T). GDD 5.6 Saber Bandit: "1-2 Saber slashes
    /// (rhythm 0.5 s then 0.35 s)" — e.g. slashGapsSeconds = [0.5] for a two-slash combo.
    /// Asset: Assets/_Project/Data/Attacks/Rhythm_SaberBandit.asset.
    /// </summary>
    [CreateAssetMenu(menuName = "Sightless/Enemies/Enemy Rhythm", fileName = "Rhythm_")]
    public sealed class EnemyRhythm : ScriptableObject
    {
        [Tooltip("Seconds from scene start to the first slash's Active start (plus each enemy's phase offset).")]
        [SerializeField, Min(0f)] private float firstActiveDelaySeconds = 2f;

        [Tooltip("Gaps between consecutive slashes inside one combo (s). Empty = single slash.")]
        [SerializeField] private float[] slashGapsSeconds = new float[0];

        [Tooltip("Seconds from the last slash of a combo to the first slash of the next combo.")]
        [SerializeField, Min(0.5f)] private float comboIntervalSeconds = 4f;

        [Tooltip("How far ahead of Tell 1 a slash is planned and its cues handed to PlayScheduled (s).")]
        [SerializeField, Range(0.02f, 0.5f)] private float scheduleAheadSeconds = 0.1f;

        /// <summary>Delay to the first Active start (s).</summary>
        public float FirstActiveDelaySeconds => firstActiveDelaySeconds;
        /// <summary>Number of slashes per combo.</summary>
        public int SlashesPerCombo => (slashGapsSeconds?.Length ?? 0) + 1;
        /// <summary>Gap after slash <paramref name="index"/> within a combo (index &lt; SlashesPerCombo - 1).</summary>
        public float GapAfter(int index) => Mathf.Max(0.05f, slashGapsSeconds[index]);
        /// <summary>Last slash to next combo (s).</summary>
        public float ComboIntervalSeconds => comboIntervalSeconds;
        /// <summary>Planning lookahead (s).</summary>
        public float ScheduleAheadSeconds => scheduleAheadSeconds;
    }
}
