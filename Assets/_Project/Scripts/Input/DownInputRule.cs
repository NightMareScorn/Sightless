using System;

namespace Sightless.Input
{
    /// <summary>
    /// Decides whether an analog direction counts as "Down" for Down+Jump (drop-through,
    /// GDD 2.1) and Down+Strike (dive, GDD 2.5). Draft GD-06 rule: the stick counts as Down
    /// only when <c>y ≤ −threshold</c> and <c>|y| &gt; |x|</c>, so a diagonal run never drops
    /// through a platform. Digital Down bindings (keys, d-pad) bypass this rule.
    /// </summary>
    /// <example>
    /// <code>
    /// bool down = DownInputRule.IsDown(move.x, move.y, 0.6f); // (0.2, -0.8) → true, (0.7, -0.65) → false
    /// </code>
    /// </example>
    public static class DownInputRule
    {
        /// <summary>Default stick threshold from the draft GD-06 key table.</summary>
        public const float DEFAULT_THRESHOLD = 0.6f;

        /// <summary>True if the direction (<paramref name="x"/>, <paramref name="y"/>) counts as Down.</summary>
        /// <param name="threshold">Minimum downward deflection, 0..1.</param>
        public static bool IsDown(float x, float y, float threshold)
        {
            return y <= -threshold && Math.Abs(y) > Math.Abs(x);
        }
    }
}
