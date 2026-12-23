using System;
using System.Collections.Generic;

namespace Sightless.UI.Menu
{
    /// <summary>One line of the credits.</summary>
    public readonly struct CreditsLine
    {
        /// <summary>What it says (may be empty: a gap).</summary>
        public readonly string Text;
        /// <summary>True for a line written as "# ...": drawn in Gold.</summary>
        public readonly bool IsHeading;

        /// <summary>Creates a line.</summary>
        public CreditsLine(string text, bool isHeading)
        {
            Text = text;
            IsHeading = isHeading;
        }
    }

    /// <summary>
    /// The credits as plain C# (DEV-17): reads the text and says how far it has scrolled. The first line starts just under the
    /// screen; the roll goes up at <see cref="SCROLL_SPEED"/> until the last line is in the middle, rests there for
    /// <see cref="HOLD_SECONDS"/>, and is done. Units are those of the 640 × 360 layout, y = 0 is the middle of the screen.
    /// </summary>
    public sealed class CreditsRoll
    {
        /// <summary>Speed (px/s).</summary>
        public const float SCROLL_SPEED = 24f;
        /// <summary>From the last line reaching the middle to the end (s).</summary>
        public const float HOLD_SECONDS = 2f;

        private const string HEADING = "# ";

        private readonly float _travel;
        private float _elapsed;

        /// <summary>Creates a roll of <paramref name="text"/> on a screen that reaches <paramref name="halfHeight"/> above and below its middle.</summary>
        public CreditsRoll(string text, float halfHeight = 180f)
        {
            Lines = Parse(text);
            StartY = -halfHeight - MenuUi.LINE_HEIGHT * 0.5f;
            _travel = -StartY + Math.Max(0, Lines.Count - 1) * MenuUi.LINE_HEIGHT;
        }

        /// <summary>The lines, top to bottom.</summary>
        public IReadOnlyList<CreditsLine> Lines { get; }
        /// <summary>Where the first line starts.</summary>
        public float StartY { get; }
        /// <summary>When the last line reaches the middle (s).</summary>
        public float LastLineSeconds => _travel / SCROLL_SPEED;
        /// <summary>When the roll is done (s).</summary>
        public float TotalSeconds => LastLineSeconds + HOLD_SECONDS;
        /// <summary>True when the page closes by itself.</summary>
        public bool IsDone => _elapsed >= TotalSeconds;

        /// <summary>Time goes on.</summary>
        public void Advance(float seconds) => _elapsed += seconds;

        /// <summary>Height of line <paramref name="index"/> now.</summary>
        public float LineY(int index) =>
            StartY - index * MenuUi.LINE_HEIGHT + Math.Min(_travel, _elapsed * SCROLL_SPEED);

        /// <summary>Splits the file: "# " marks a heading, empty lines stay as gaps, those before the first and after the last line go.</summary>
        public static List<CreditsLine> Parse(string text)
        {
            var lines = new List<CreditsLine>();
            foreach (string raw in (text ?? string.Empty).Trim('\uFEFF', '\r', '\n', ' ', '\t').Split('\n'))
            {
                string line = raw.Trim();
                bool heading = line.StartsWith(HEADING, StringComparison.Ordinal);
                lines.Add(new CreditsLine(heading ? line.Substring(HEADING.Length).Trim() : line, heading));
            }
            return lines;
        }
    }
}
