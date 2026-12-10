using Sightless.Input;

namespace Sightless.Dialogue
{
    /// <summary>
    /// Which layout key icons show (DEV-06 spec E): the one the last Strike / Parry / Dodge / Tap press came from; the mouse
    /// layout until anything is pressed. Presses that belong to neither (a gamepad, Q13) change nothing. Pure.
    /// </summary>
    public sealed class KeyLayoutTracker
    {
        /// <summary>The layout icons show now.</summary>
        public KeyLayout Current { get; private set; } = KeyLayout.Mouse;

        /// <summary>True once a press from either layout was seen.</summary>
        public bool HasSeenPress { get; private set; }

        /// <summary>A combat key was pressed from <paramref name="layout"/> (null: neither layout).</summary>
        public void Note(KeyLayout? layout)
        {
            if (!layout.HasValue) return;
            Current = layout.Value;
            HasSeenPress = true;
        }
    }
}
