using System;
using UnityEngine;

namespace Sightless.Combat
{
    /// <summary>
    /// Frame data of one player Strike (GDD 2.5): Startup / Active / Recovery in frames at
    /// <see cref="StrikeFrameData.FrameRate"/> fps, and its damage.
    /// </summary>
    [Serializable]
    public struct StrikeMove
    {
        [Tooltip("Frames before the blade can hit.")]
        [SerializeField, Min(0)] private int startupFrames;
        [Tooltip("Frames the blade can hit.")]
        [SerializeField, Min(1)] private int activeFrames;
        [Tooltip("Frames after Active before the next action. Dodge may cancel these.")]
        [SerializeField, Min(0)] private int recoveryFrames;
        [Tooltip("Damage inside a damage window (GDD 2.5).")]
        [SerializeField, Min(0)] private int damage;

        /// <summary>Creates a move.</summary>
        public StrikeMove(int startupFrames, int activeFrames, int recoveryFrames, int damage)
        {
            this.startupFrames = startupFrames;
            this.activeFrames = activeFrames;
            this.recoveryFrames = recoveryFrames;
            this.damage = damage;
        }

        /// <summary>Startup frames.</summary>
        public int StartupFrames => startupFrames;
        /// <summary>Active frames.</summary>
        public int ActiveFrames => activeFrames;
        /// <summary>Recovery frames.</summary>
        public int RecoveryFrames => recoveryFrames;
        /// <summary>Damage.</summary>
        public int Damage => damage;
        /// <summary>Startup + Active + Recovery.</summary>
        public int TotalFrames => startupFrames + activeFrames + recoveryFrames;

        /// <inheritdoc />
        public override string ToString() => $"{startupFrames}/{activeFrames}/{recoveryFrames} ({damage} dmg)";
    }

    /// <summary>
    /// Every Strike move of the player (GDD 2.5) in plain C#, so <see cref="StrikeComboModel"/> is tested
    /// without assets. Built from <see cref="StrikeConfig"/> or <see cref="GddDefault"/>.
    /// </summary>
    public sealed class StrikeFrameData
    {
        /// <summary>Number of ground combo hits.</summary>
        public const int COMBO_LENGTH = 3;

        private readonly StrikeMove[] _combo;

        /// <summary>Creates the data.</summary>
        /// <param name="combo">The three ground hits in order.</param>
        /// <param name="air">The air Strike.</param>
        /// <param name="counter">The Counter.</param>
        /// <param name="comboWindowSeconds">A press this long after a hit's Recovery ends still chains (s).</param>
        /// <param name="frameRate">Frames per second of the frame data.</param>
        public StrikeFrameData(StrikeMove[] combo, StrikeMove air, StrikeMove counter, double comboWindowSeconds,
            double frameRate)
        {
            if (combo == null || combo.Length != COMBO_LENGTH)
                throw new ArgumentException($"the combo needs {COMBO_LENGTH} hits", nameof(combo));
            if (frameRate <= 0.0) throw new ArgumentOutOfRangeException(nameof(frameRate));
            _combo = (StrikeMove[])combo.Clone();
            Air = air;
            Counter = counter;
            ComboWindowSeconds = comboWindowSeconds;
            FrameRate = frameRate;
        }

        /// <summary>GDD 2.5: 6/5/15 (10), 8/5/18 (10), 11/6/30 (18); air 6/5/12 (10); Counter 3/5/14 (35); 0.3 s; 60 fps.</summary>
        public static StrikeFrameData GddDefault => new StrikeFrameData(
            new[] { new StrikeMove(6, 5, 15, 10), new StrikeMove(8, 5, 18, 10), new StrikeMove(11, 6, 30, 18) },
            new StrikeMove(6, 5, 12, 10),
            new StrikeMove(3, 5, 14, 35),
            0.3, 60.0);

        /// <summary>Ground combo hit <paramref name="index"/> (0..2).</summary>
        public StrikeMove Combo(int index) => _combo[index];
        /// <summary>The air Strike.</summary>
        public StrikeMove Air { get; }
        /// <summary>The Counter.</summary>
        public StrikeMove Counter { get; }
        /// <summary>Chain window after Recovery (s).</summary>
        public double ComboWindowSeconds { get; }
        /// <summary>Frames per second.</summary>
        public double FrameRate { get; }

        /// <summary>Frames to seconds.</summary>
        public double Seconds(int frames) => frames / FrameRate;
    }
}
