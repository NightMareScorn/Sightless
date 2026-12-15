namespace Sightless.World
{
    /// <summary>
    /// Something of the area that goes back to how the loop starts when the Disciple wakes at the Ash Shrine (GDD 2.7;
    /// DEV-14): e.g. the arena door of R10 that locks behind the player (LD-02). List it in <see cref="DreamLoop"/>.
    /// Enemies are reset through their <see cref="Room"/>; Shrines, doors and teapots through <see cref="DreamLoopState"/>.
    /// </summary>
    public interface IDreamResettable
    {
        /// <summary>The screen is black and the area is being reset: go back to the start of a loop.</summary>
        void OnDreamReset();
    }
}
