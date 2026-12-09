using System;

namespace Sightless.Audio
{
    /// <summary>
    /// The low-health heartbeat of the HUD (GDD 2.6, 3.4; DEV-08 spec C), as plain C#: it beats while the player is alive
    /// at or under the low-health threshold (20% of max), one beat every <see cref="IntervalSeconds"/> (~0.8 s), the first
    /// beat at once; it stops when health goes above the threshold or the player dies. Beats are handed out a little
    /// ahead (<c>lookahead</c>) so they can be scheduled on the dsp clock and keep an even pulse.
    /// </summary>
    public sealed class HeartbeatModel
    {
        /// <summary>Creates a stopped heartbeat.</summary>
        public HeartbeatModel(double intervalSeconds = 0.8) => IntervalSeconds = intervalSeconds;

        /// <summary>Seconds between beats; may change live.</summary>
        public double IntervalSeconds { get; set; }
        /// <summary>True while beating.</summary>
        public bool IsBeating { get; private set; }
        /// <summary>Time of the next beat not handed out yet (NaN when stopped).</summary>
        public double NextBeat { get; private set; } = double.NaN;

        /// <summary>True when the heartbeat should play: alive and health in (0, lowFraction × max].</summary>
        public static bool ShouldBeat(int health, int maxHealth, float lowFraction, bool alive) =>
            alive && health > 0 && health <= lowFraction * maxHealth + 1e-4;

        /// <summary>
        /// Call every frame. Returns true with the time of a beat to schedule when one falls within
        /// <paramref name="lookahead"/> of <paramref name="now"/>; <paramref name="shouldBeat"/> false stops it.
        /// </summary>
        public bool TryNextBeat(double now, bool shouldBeat, double lookahead, out double beatTime)
        {
            beatTime = double.NaN;
            if (!shouldBeat)
            {
                IsBeating = false;
                NextBeat = double.NaN;
                return false;
            }
            if (!IsBeating)
            {
                IsBeating = true;
                NextBeat = now;
            }
            if (NextBeat > now + lookahead) return false;
            beatTime = Math.Max(NextBeat, now);
            NextBeat = beatTime + Math.Max(0.05, IntervalSeconds);
            return true;
        }
    }
}
