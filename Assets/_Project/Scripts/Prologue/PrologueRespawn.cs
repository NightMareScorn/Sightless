using System.Collections.Generic;
using UnityEngine;

namespace Sightless.Prologue
{
    /// <summary>One enemy to reset after a Prologue respawn.</summary>
    public readonly struct PrologueEnemyReset
    {
        /// <summary>The enemy.</summary>
        public readonly PrologueEnemy Enemy;
        /// <summary>Comes back out of the fight (beat 6's right bandit while the Elder holds it).</summary>
        public readonly bool Held;

        /// <summary>Creates a reset.</summary>
        public PrologueEnemyReset(PrologueEnemy enemy, bool held)
        {
            Enemy = enemy;
            Held = held;
        }
    }

    /// <summary>What a Prologue respawn does in one beat (LD-01 spec F).</summary>
    public readonly struct PrologueRespawnPlan
    {
        /// <summary>The beat being replayed.</summary>
        public readonly int Beat;
        /// <summary>Feet position of the Disciple.</summary>
        public readonly Vector2 Point;
        /// <summary>Where the Elder is put.</summary>
        public readonly float ElderX;
        /// <summary>The Elder stays at <see cref="ElderX"/> (a fight); otherwise it follows.</summary>
        public readonly bool ElderHolds;
        /// <summary>The enemies of this beat, back at their start with full health. Earlier beats' dead stay dead.</summary>
        public readonly IReadOnlyList<PrologueEnemyReset> Resets;
        /// <summary>Tea charges after the respawn (2). Health is full; nothing else is lost.</summary>
        public readonly int TeaCharges;
        /// <summary>The CALL after the respawn: P0-01 "Up! Again.". No TEACH, no Tell 1 preview.</summary>
        public const string CALL = "P0-01";

        /// <summary>Creates a plan.</summary>
        public PrologueRespawnPlan(int beat, Vector2 point, float elderX, bool elderHolds,
            IReadOnlyList<PrologueEnemyReset> resets, int teaCharges)
        {
            Beat = beat;
            Point = point;
            ElderX = elderX;
            ElderHolds = elderHolds;
            Resets = resets;
            TeaCharges = teaCharges;
        }
    }

    /// <summary>
    /// The Prologue's death rule (GDD 5.2; LD-01 spec F) as a pure function: back at the start of the beat being played,
    /// full health, Tea back to 2, no penalty; that beat's enemies back at full health where they started (beat 6: the right
    /// bandit held again, the Elder back at 157); enemies of earlier beats stay dead.
    /// </summary>
    public static class PrologueRespawn
    {
        private static readonly PrologueEnemyReset[] None = new PrologueEnemyReset[0];

        /// <summary>The respawn for a death in <paramref name="beat"/>.</summary>
        public static PrologueRespawnPlan Plan(int beat, in PrologueLayout layout, in PrologueSettings settings)
        {
            return new PrologueRespawnPlan(beat, layout.RespawnPoint(beat), layout.ElderRespawnX(beat),
                PrologueEnums.ArenaOf(beat).HasValue, ResetsFor(beat), settings.teaCharges);
        }

        /// <summary>The enemies a respawn in <paramref name="beat"/> resets.</summary>
        public static IReadOnlyList<PrologueEnemyReset> ResetsFor(int beat)
        {
            switch (beat)
            {
                case 2:
                case 3: return new[] { new PrologueEnemyReset(PrologueEnemy.Saber, false) };
                case 4: return new[] { new PrologueEnemyReset(PrologueEnemy.Spearman, false) };
                case 5: return new[] { new PrologueEnemyReset(PrologueEnemy.DartThrower, false) };
                case 6:
                    return new[]
                    {
                        new PrologueEnemyReset(PrologueEnemy.BanditLeft, false),
                        new PrologueEnemyReset(PrologueEnemy.BanditRight, true),
                    };
                default: return None;
            }
        }
    }
}
