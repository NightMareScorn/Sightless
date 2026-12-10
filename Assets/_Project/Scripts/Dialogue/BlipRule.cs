using System;

namespace Sightless.Dialogue
{
    /// <summary>
    /// Text blip rules (GDD 3.6; DEV-06 spec B, Q4). Only letters and digits count (spaces, punctuation, "—", "…" and
    /// quotes do not); a blip sounds on the 1st, 3rd, 5th… counted character, so a line has ⌈counted / 2⌉ blips
    /// ("Saber!" = 3). The pitch is the speaker's base × (1 ± 5 %), random. Pure.
    /// </summary>
    public static class BlipRule
    {
        /// <summary>True when <paramref name="c"/> counts towards blips (a letter or a digit).</summary>
        public static bool IsCounted(char c) => char.IsLetterOrDigit(c);

        /// <summary>Counted characters among the first <paramref name="visible"/> characters of <paramref name="text"/>.</summary>
        public static int CountedIn(string text, int visible)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            int end = Math.Min(Math.Max(visible, 0), text.Length);
            int n = 0;
            for (int i = 0; i < end; i++)
                if (IsCounted(text[i])) n++;
            return n;
        }

        /// <summary>Blips due once <paramref name="counted"/> characters are shown: ⌈counted / perBlip⌉.</summary>
        public static int BlipsFor(int counted, int perBlip)
        {
            if (counted <= 0) return 0;
            int p = Math.Max(1, perBlip);
            return (counted + p - 1) / p;
        }

        /// <summary>Blips of a whole TALK / TEACH / CHOICE line.</summary>
        public static int Count(string text, int perBlip) => BlipsFor(CountedIn(text, text?.Length ?? 0), perBlip);

        /// <summary>
        /// Blip pitch: <paramref name="basePitch"/> × (1 + (2r − 1) × <paramref name="variation"/>), r =
        /// <paramref name="random01"/> clamped to 0..1.
        /// </summary>
        public static float Pitch(float basePitch, float variation, float random01)
        {
            float r = random01 < 0f ? 0f : random01 > 1f ? 1f : random01;
            return basePitch * (1f + (2f * r - 1f) * variation);
        }
    }

    /// <summary>
    /// Turns the growing count of shown characters into blips for one line: at most one blip per call (frame), so
    /// several characters in one frame never stack sounds; the ones skipped are dropped. Stops for good once the line is
    /// revealed by a press (spec B: the rest shows at once, the blips stop).
    /// </summary>
    public sealed class BlipCounter
    {
        private int _emitted;
        private bool _stopped;

        /// <summary>Characters per blip.</summary>
        public int CharactersPerBlip { get; set; } = 2;

        /// <summary>Blips played for this line.</summary>
        public int Played { get; private set; }

        /// <summary>Starts a new line.</summary>
        public void Reset()
        {
            _emitted = 0;
            _stopped = false;
            Played = 0;
        }

        /// <summary>No more blips for this line.</summary>
        public void Stop() => _stopped = true;

        /// <summary>1 when a blip is due now that <paramref name="countedVisible"/> counted characters show, else 0.</summary>
        public int Advance(int countedVisible)
        {
            if (_stopped) return 0;
            int due = BlipRule.BlipsFor(countedVisible, CharactersPerBlip);
            if (due <= _emitted) return 0;
            _emitted = due;
            Played++;
            return 1;
        }
    }
}
