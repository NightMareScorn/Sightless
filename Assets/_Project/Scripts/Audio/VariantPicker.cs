using System.Collections.Generic;

namespace Sightless.Audio
{
    /// <summary>
    /// Picks which variant of a sound to play (the <c>_a</c>, <c>_b</c>, <c>_c</c> files of one cue,
    /// GDD 3.2 and 3.5): a random one, but never the one played last, so two attacks in a row do
    /// not sound identical. Pure logic; the caller keeps the last index and supplies the random number.
    /// </summary>
    /// <example>
    /// <code>
    /// AudioClip clip = VariantPicker.Pick(config.PartialClips, ref _lastPartial, Random.value);
    /// </code>
    /// </example>
    public static class VariantPicker
    {
        /// <summary>
        /// Index of the next variant out of <paramref name="count"/>, different from
        /// <paramref name="last"/> whenever there are two or more. Returns -1 when there are none.
        /// </summary>
        /// <param name="count">Number of variants.</param>
        /// <param name="last">Index played last, or -1 for none yet.</param>
        /// <param name="random01">A random number in 0..1.</param>
        public static int Next(int count, int last, float random01)
        {
            if (count <= 0) return -1;
            if (count == 1) return 0;

            bool hasLast = last >= 0 && last < count;
            int choices = hasLast ? count - 1 : count;
            int pick = (int)(random01 * choices);
            if (pick >= choices) pick = choices - 1;
            if (pick < 0) pick = 0;
            return hasLast && pick >= last ? pick + 1 : pick;
        }

        /// <summary>
        /// The next variant of <paramref name="items"/>, updating <paramref name="last"/>.
        /// Returns the default value (null for clips) when the list is null or empty.
        /// </summary>
        public static T Pick<T>(IReadOnlyList<T> items, ref int last, float random01)
        {
            int index = Next(items != null ? items.Count : 0, last, random01);
            if (index < 0) return default;
            last = index;
            return items[index];
        }
    }
}
