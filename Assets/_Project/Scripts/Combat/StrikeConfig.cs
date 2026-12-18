using UnityEngine;

namespace Sightless.Combat
{
    /// <summary>
    /// The player's Strike (GDD 2.5): three-hit ground combo, air Strike, Counter, chain window and reach.
    /// Asset: Assets/_Project/Data/Config/StrikeConfig.asset (next to PlayerMovementConfig).
    /// </summary>
    [CreateAssetMenu(menuName = "Sightless/Combat/Strike Config", fileName = "StrikeConfig")]
    public sealed class StrikeConfig : ScriptableObject
    {
        [Tooltip("Frames per second of the frame data below. GDD 2.5: 60.")]
        [SerializeField, Min(1f)] private float frameRate = 60f;

        [Tooltip("Ground combo, in order. GDD 2.5: 6/5/15 (10), 8/5/18 (10), 11/6/30 (18).")]
        [SerializeField] private StrikeMove[] combo =
        {
            new StrikeMove(6, 5, 15, 10),
            new StrikeMove(8, 5, 18, 10),
            new StrikeMove(11, 6, 30, 18),
        };

        [Tooltip("Strike in the air: no combo. GDD 2.5: 6/5/12 (10).")]
        [SerializeField] private StrikeMove air = new StrikeMove(6, 5, 12, 10);

        [Tooltip("First Strike into a Stagger: i-frames for the whole move. GDD 2.5: 3/5/14 (35).")]
        [SerializeField] private StrikeMove counter = new StrikeMove(3, 5, 14, 35);

        [Tooltip("A press this long after a hit's Recovery ends still goes to the next hit (s). GDD 2.5: 0.3.")]
        [SerializeField, Range(0f, 1f)] private float comboWindowSeconds = 0.3f;

        [Tooltip("|A/D| (Move.x) from which walking cancels the Recovery of a ground Strike (GDD 2.5, DEV-07 V3). " +
                 "Keys give 1; a stick must be pushed at least this far.")]
        [SerializeField, Range(0.05f, 1f)] private float moveCancelThreshold = 0.5f;

        [Header("Reach (not in the GDD; plan Q8)")]
        [Tooltip("How far in front of the player's centre the blade reaches (u).")]
        [SerializeField, Min(0.1f)] private float reach = 1.5f;
        [Tooltip("Height of the hit box, centred on the player's body (u).")]
        [SerializeField, Min(0.1f)] private float reachHeight = 2f;

        /// <summary>Forward reach (u).</summary>
        public float Reach => reach;
        /// <summary>Hit box height (u).</summary>
        public float ReachHeight => reachHeight;
        /// <summary>|Move.x| from which walking cancels a ground Strike's Recovery (V3).</summary>
        public float MoveCancelThreshold => moveCancelThreshold;

        /// <summary>Plain-C# copy of the frame data for <see cref="StrikeComboModel"/>.</summary>
        public StrikeFrameData ToFrameData() => new StrikeFrameData(combo, air, counter, comboWindowSeconds, frameRate);

        private void OnValidate()
        {
            if (combo == null || combo.Length != StrikeFrameData.COMBO_LENGTH)
                Debug.LogWarning($"[StrikeConfig] {name}: the combo needs exactly {StrikeFrameData.COMBO_LENGTH} hits.", this);
        }
    }
}
