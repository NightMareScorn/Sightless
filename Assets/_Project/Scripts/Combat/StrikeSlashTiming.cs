namespace Sightless.Combat
{
    /// <summary>
    /// ART-14: which frame of the slash picture shows at a time. Frame 0 for the whole Active window, then frames 1 and 2
    /// for <c>tailFrameSeconds</c> each, then nothing. Pure, so it is tested without a scene.
    /// </summary>
    public static class StrikeSlashTiming
    {
        /// <summary>Frames of a slash sheet.</summary>
        public const int FRAMES = 3;
        /// <summary>Game frames each tail frame (1 and 2) shows.</summary>
        public const int TAIL_GAME_FRAMES = 2;

        /// <summary>
        /// The slash frame (0..2) at <paramref name="now"/>, or -1 when it is not shown (before Active, or after the tail).
        /// </summary>
        /// <param name="now">Time on the combat clock.</param>
        /// <param name="activeTime">First Active frame.</param>
        /// <param name="activeSeconds">Length of Active.</param>
        /// <param name="tailFrameSeconds">Time each of frames 1 and 2 shows.</param>
        public static int Frame(double now, double activeTime, double activeSeconds, double tailFrameSeconds)
        {
            if (now < activeTime) return -1;
            double t = now - activeTime;
            if (t < activeSeconds) return 0;
            t -= activeSeconds;
            if (t < tailFrameSeconds) return 1;
            if (t < 2.0 * tailFrameSeconds) return 2;
            return -1;
        }

        /// <summary>Index of the sheet for a move: 0..2 strike 1..3 (the air Strike uses 1), 3 the Counter.</summary>
        public static int SheetIndex(StrikeKind kind, int comboIndex)
        {
            if (kind == StrikeKind.Counter) return 3;
            if (kind == StrikeKind.Air) return 0;
            return comboIndex < 0 ? 0 : comboIndex > 2 ? 2 : comboIndex;
        }
    }
}
