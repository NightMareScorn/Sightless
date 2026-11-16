namespace Sightless.Input
{
    /// <summary>
    /// Pure rule for the OS cursor (GD-06 KB+M). The mouse is buttons only: Strike and Parry
    /// on click, never aiming. While the game is being played the cursor is hidden and
    /// locked so a click can never land outside the window; when paused, or when the
    /// window has lost focus, the cursor is shown and free.
    /// </summary>
    public static class CursorPolicy
    {
        /// <summary>True when the cursor should be hidden and locked.</summary>
        /// <param name="paused">The player opened the pause state (Esc) or a menu asked for the cursor.</param>
        /// <param name="hasFocus">The game window has focus.</param>
        public static bool ShouldLock(bool paused, bool hasFocus) => !paused && hasFocus;
    }
}
