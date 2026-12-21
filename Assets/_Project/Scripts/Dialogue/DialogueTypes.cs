using System;
using System.Globalization;

namespace Sightless.Dialogue
{
    /// <summary>How a line is shown (GDD 3.6, DEV-06 spec B).</summary>
    public enum DialogueMode
    {
        /// <summary>Typed out at 40 characters/s; E / Enter reveals the rest, then advances.</summary>
        Talk = 0,
        /// <summary>Typed like TALK, then moves on by itself 1.2 s after it is complete.</summary>
        Teach = 1,
        /// <summary>Shown whole at once with one blip, gone after 1.0 s; never waits, never locks (GDD 2.9).</summary>
        Call = 2,
        /// <summary>Typed like TALK, then two buttons (labels from the data); without labels the caller answers.</summary>
        Choice = 3,
    }

    /// <summary>Who speaks a line (the <c>speaker</c> column).</summary>
    public enum DialogueSpeakerId
    {
        /// <summary>The Elder (Prologue).</summary>
        Elder = 0,
        /// <summary>The Master (Hub, Listening Hall, Vows).</summary>
        Master = 1,
        /// <summary>System text: no name, no blip.</summary>
        System = 2,
        /// <summary>The Disciple's own reminders (DEV-15, the boss room): the Master's blip 15 % higher.</summary>
        Disciple = 3,
    }

    /// <summary>The action a key hint teaches (the part of the <c>hint</c> column before the colon).</summary>
    public enum HintAction
    {
        /// <summary>Parry (against every ordinary weapon, DEV-28).</summary>
        Parry = 0,
        /// <summary>Dodge (against a boss's dangerous attack).</summary>
        Dodge = 1,
        /// <summary>Strike (no attack is answered by it since DEV-28; kept for the hint column).</summary>
        Strike = 2,
        /// <summary>Jump.</summary>
        Jump = 3,
        /// <summary>Tap (echolocation).</summary>
        Tap = 4,
        /// <summary>Drink Tea.</summary>
        Tea = 5,
    }

    /// <summary>When a key hint appears (GDD 5.2, 2.9; DEV-06 spec E).</summary>
    public enum HintCondition
    {
        /// <summary>After the player was hit <c>Amount</c> times by the matching weapon; off after one right answer.</summary>
        Hits = 0,
        /// <summary>After <c>Amount</c> seconds without moving or jumping; the line is shown again with the icon.</summary>
        Idle = 1,
        /// <summary><c>Amount</c> seconds after the line appeared, unless the action was done.</summary>
        Wait = 2,
    }

    /// <summary>
    /// A parsed <c>hint</c> cell such as <c>Parry:hits2</c> or <c>Tea:wait3</c>. The default value means "no hint".
    /// </summary>
    [Serializable]
    public struct DialogueHint : IEquatable<DialogueHint>
    {
        [UnityEngine.SerializeField] private bool present;
        [UnityEngine.SerializeField] private HintAction action;
        [UnityEngine.SerializeField] private HintCondition condition;
        [UnityEngine.SerializeField] private int amount;

        /// <summary>Creates a hint.</summary>
        public DialogueHint(HintAction action, HintCondition condition, int amount)
        {
            present = true;
            this.action = action;
            this.condition = condition;
            this.amount = amount;
        }

        /// <summary>True when the line has a hint.</summary>
        public bool HasHint => present;
        /// <summary>The action whose key is shown.</summary>
        public HintAction Action => action;
        /// <summary>When the icon appears.</summary>
        public HintCondition Condition => condition;
        /// <summary>Hits for <see cref="HintCondition.Hits"/>, seconds for idle / wait.</summary>
        public int Amount => amount;

        /// <summary>
        /// Parses <c>Action:conditionN</c> (action and condition case-insensitive, N ≥ 1). An empty or blank cell is a
        /// valid "no hint" and returns true with the default value.
        /// </summary>
        public static bool TryParse(string cell, out DialogueHint hint)
        {
            hint = default;
            if (string.IsNullOrWhiteSpace(cell)) return true;
            string[] parts = cell.Trim().Split(':');
            if (parts.Length != 2) return false;
            if (!Enum.TryParse(parts[0].Trim(), true, out HintAction a) || !Enum.IsDefined(typeof(HintAction), a)
                || int.TryParse(parts[0].Trim(), out _)) return false;

            string c = parts[1].Trim().ToLowerInvariant();
            int digits = 0;
            while (digits < c.Length && char.IsLetter(c[digits])) digits++;
            string word = c.Substring(0, digits);
            string number = c.Substring(digits);
            HintCondition cond;
            switch (word)
            {
                case "hits": cond = HintCondition.Hits; break;
                case "idle": cond = HintCondition.Idle; break;
                case "wait": cond = HintCondition.Wait; break;
                default: return false;
            }
            if (!int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int n) || n < 1) return false;
            hint = new DialogueHint(a, cond, n);
            return true;
        }

        /// <summary>The cell text, e.g. "Parry:hits2"; empty for no hint.</summary>
        public override string ToString() =>
            present ? $"{action}:{condition.ToString().ToLowerInvariant()}{amount}" : string.Empty;

        /// <inheritdoc />
        public bool Equals(DialogueHint other) =>
            present == other.present && (!present || action == other.action && condition == other.condition && amount == other.amount);

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is DialogueHint h && Equals(h);

        /// <inheritdoc />
        public override int GetHashCode() => present ? ((int)action * 31 + (int)condition) * 131 + amount : 0;
    }
}
