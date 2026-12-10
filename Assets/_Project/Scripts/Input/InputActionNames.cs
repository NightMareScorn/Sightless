namespace Sightless.Input
{
    /// <summary>
    /// Names of the action map and actions in <c>Assets/_Project/Input/SightlessControls.inputactions</c>.
    /// Bindings (which keys and buttons) live only in that asset; code refers to actions by
    /// these names, so rebinding never needs a code change.
    /// </summary>
    public static class InputActionNames
    {
        /// <summary>The gameplay action map.</summary>
        public const string GAMEPLAY_MAP = "Gameplay";

        /// <summary>Vector2: run left/right (x), up/down (y).</summary>
        public const string MOVE = "Move";

        /// <summary>Button: "down" held, for drop-through (hold, GDD 2.9) and Down+Strike (dive, GDD 2.5).</summary>
        public const string DOWN = "Down";

        /// <summary>Button: jump / double jump (GDD 2.1).</summary>
        public const string JUMP = "Jump";

        /// <summary>Button: roll on ground, air-dash in air (GDD 2.2).</summary>
        public const string DODGE = "Dodge";

        /// <summary>Button: parry (GDD 2.3, 2.4). Timing-judged.</summary>
        public const string PARRY = "Parry";

        /// <summary>Button: sword strike; becomes Counter on a staggered enemy (GDD 2.5).</summary>
        public const string STRIKE = "Strike";

        /// <summary>Button: tap the sword tip for echolocation (GDD 4.1).</summary>
        public const string TAP = "Tap";

        /// <summary>Button: drink Tea (GDD 2.6).</summary>
        public const string TEA = "Tea";

        /// <summary>Button: use Shrine, sign a Vow, advance dialogue (E, Enter, numpad Enter).</summary>
        public const string INTERACT = "Interact";
    }
}
