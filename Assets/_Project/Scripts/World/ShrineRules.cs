namespace Sightless.World
{
    /// <summary>What a Shrine is (GDD 5.3; DEV-14, decided 14/12).</summary>
    public enum ShrineKind
    {
        /// <summary>Where the Disciple wakes after the dream loop. Always touched; teleport only, no refill.</summary>
        Ash,
        /// <summary>A Shrine on the way (R4): teleport only, no refill.</summary>
        Waypoint,
        /// <summary>A rest Shrine (R13, before the boss): E refills health and Tea, then the teleport menu.</summary>
        Rest,
    }

    /// <summary>The Shrine rules of DEV-14, as pure functions.</summary>
    public static class ShrineRules
    {
        /// <summary>True when E at this kind of Shrine refills health and Tea (every press; passing by never does).</summary>
        public static bool Refills(ShrineKind kind) => kind == ShrineKind.Rest;

        /// <summary>True for the kind that is touched from the start of every loop.</summary>
        public static bool AlwaysTouched(ShrineKind kind) => kind == ShrineKind.Ash;

        /// <summary>
        /// True when E at a Shrine acts: the body is in its zone, no dialogue holds E, the Disciple is playing (not dying,
        /// not being moved back to SafeGround) and no control lock holds (drinking, a locking dialogue, the menu).
        /// </summary>
        public static bool MayInteract(bool inZone, bool dialogueHoldsInteract, bool playing, bool controlsLocked) =>
            inZone && !dialogueHoldsInteract && playing && !controlsLocked;

        /// <summary>True when passing a Shrine may touch it: the body in its zone while playing.</summary>
        public static bool MayTouch(bool inZone, bool playing) => inZone && playing;
    }
}
