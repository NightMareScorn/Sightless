namespace Sightless.Prologue
{
    /// <summary>The enemies of the Prologue (LD-01 spec B, E).</summary>
    public enum PrologueEnemy
    {
        /// <summary>Saber Bandit of arena A (beats 2–3).</summary>
        Saber = 0,
        /// <summary>Spearman of arena B (beat 4).</summary>
        Spearman = 1,
        /// <summary>Dart Thrower on the roof of arena C (beat 5).</summary>
        DartThrower = 2,
        /// <summary>The left Saber Bandit of arena D (beat 6), behind the player.</summary>
        BanditLeft = 3,
        /// <summary>The right Saber Bandit of arena D (beat 6), held by the Elder until the left one dies.</summary>
        BanditRight = 4,
    }

    /// <summary>The locked sections of the Prologue (LD-01 spec D): two invisible walls and a held camera each.</summary>
    public enum PrologueArena
    {
        /// <summary>Arena A, x 58–78 (beats 2–3).</summary>
        A = 0,
        /// <summary>Arena B, x 86–106 (beat 4).</summary>
        B = 1,
        /// <summary>Arena C, x 114–134 (beat 5).</summary>
        C = 2,
        /// <summary>Arena D, x 144–164 (beat 6).</summary>
        D = 3,
        /// <summary>The burning hall, x 164–182 (beat 7).</summary>
        Hall = 4,
    }

    /// <summary>The Prologue's own sounds (LD-01 spec H; placeholders until AUD-04 / AUD-05).</summary>
    public enum PrologueSound
    {
        /// <summary>The alarm bell at the start (beat 1).</summary>
        Bell = 0,
        /// <summary>Burning wood cracking before the beam falls (beat 7).</summary>
        BeamCrack = 1,
        /// <summary>The beam landing (beat 7).</summary>
        BeamFall = 2,
        /// <summary>The ordinary hit-taken sound, for the beam (beat 7).</summary>
        HitTaken = 3,
        /// <summary>The Sect Leader's flute (beat 8).</summary>
        Flute = 4,
        /// <summary>The Sect Leader's single cut (beat 8).</summary>
        Slash = 5,
        /// <summary>The Elder falling (beat 8).</summary>
        ElderFall = 6,
    }

    /// <summary>Helpers on the Prologue enums.</summary>
    public static class PrologueEnums
    {
        /// <summary>Every enemy, in order.</summary>
        public static readonly PrologueEnemy[] AllEnemies =
        {
            PrologueEnemy.Saber, PrologueEnemy.Spearman, PrologueEnemy.DartThrower, PrologueEnemy.BanditLeft,
            PrologueEnemy.BanditRight,
        };

        /// <summary>Every arena, in order.</summary>
        public static readonly PrologueArena[] AllArenas =
        {
            PrologueArena.A, PrologueArena.B, PrologueArena.C, PrologueArena.D, PrologueArena.Hall,
        };

        /// <summary>The first beat an enemy fights in (the Saber: 2, it also fights in 3).</summary>
        public static int BeatOf(PrologueEnemy e)
        {
            switch (e)
            {
                case PrologueEnemy.Saber: return 2;
                case PrologueEnemy.Spearman: return 4;
                case PrologueEnemy.DartThrower: return 5;
                default: return 6;
            }
        }

        /// <summary>The last beat an enemy fights in (the Saber: 3).</summary>
        public static int LastBeatOf(PrologueEnemy e) => e == PrologueEnemy.Saber ? 3 : BeatOf(e);

        /// <summary>The arena locked in <paramref name="beat"/>, or null for beats 1 and 8.</summary>
        public static PrologueArena? ArenaOf(int beat)
        {
            switch (beat)
            {
                case 2:
                case 3: return PrologueArena.A;
                case 4: return PrologueArena.B;
                case 5: return PrologueArena.C;
                case 6: return PrologueArena.D;
                case 7: return PrologueArena.Hall;
                default: return null;
            }
        }

        /// <summary>True for the two bandits of beat 6, hidden until it starts.</summary>
        public static bool AppearsLater(PrologueEnemy e) => e == PrologueEnemy.BanditLeft || e == PrologueEnemy.BanditRight;
    }
}
