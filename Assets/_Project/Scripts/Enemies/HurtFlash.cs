using Sightless.Combat;
using UnityEngine;

namespace Sightless.Enemies
{
    /// <summary>
    /// The red flush of an ordinary enemy's body when it takes damage (DEV-26 E, GDD v2.2): it replaces the Hurt clip, so
    /// the motion running (idle, walk, the wind-up of an attack) is never hidden. Plain C# on the game clock.
    /// <list type="bullet">
    /// <item>Any hit that removed health and did not kill (Strike, Counter, reflected darts) starts it; a hit while it runs
    /// starts it again.</item>
    /// <item>A guarded Strike (0 damage) and the killing hit never start it.</item>
    /// </list>
    /// </summary>
    public sealed class HurtFlash
    {
        private double _start = double.NegativeInfinity;

        /// <summary>Creates a flush of <paramref name="seconds"/>.</summary>
        public HurtFlash(double seconds) => Seconds = seconds;

        /// <summary>Length of one flush (s). May be changed live.</summary>
        public double Seconds { get; set; }

        /// <summary>A hit landed at <paramref name="now"/>. Returns true when it started a flush.</summary>
        public bool OnDamaged(in StrikeOutcome outcome, double now)
        {
            if (outcome.Damage <= 0 || outcome.Killed) return false;
            _start = now;
            return true;
        }

        /// <summary>True while flushing at <paramref name="now"/>.</summary>
        public bool IsOnAt(double now) => now >= _start && now < _start + Seconds;

        /// <summary>No flush (respawn).</summary>
        public void Reset() => _start = double.NegativeInfinity;

        /// <summary>
        /// Body colour: <paramref name="baseColor"/> when not flushing; while flushing, <paramref name="tint"/> multiplied
        /// onto it, or <paramref name="tint"/> itself when <paramref name="replace"/> (a placeholder block tinted by phase,
        /// whose red swing colour would hide a multiplied tint). Alpha is kept.
        /// </summary>
        public static Color Compose(Color baseColor, Color tint, bool on, bool replace)
        {
            if (!on) return baseColor;
            Color c = replace ? tint : baseColor * tint;
            c.a = baseColor.a;
            return c;
        }
    }
}
