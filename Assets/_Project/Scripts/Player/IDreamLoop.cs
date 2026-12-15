using UnityEngine;

namespace Sightless.Player
{
    /// <summary>
    /// A scene with a dream loop (GDD 2.7; DEV-14): when a death finds no Tea left, <see cref="PlayerHealth"/> asks it for the
    /// wake point (the Ash Shrine) and, on the black screen, has it reset the whole area. Implemented by
    /// <c>Sightless.World.DreamLoop</c>; an interface so the player does not depend on the world code.
    /// </summary>
    public interface IDreamLoop
    {
        /// <summary>Asked at the moment of death. True with the feet position to wake at; false = no dream loop now.</summary>
        bool TryGetWakePoint(out Vector2 feet);

        /// <summary>
        /// The screen is black (<see cref="LifeEvent.DreamReset"/>): every room and every dream-resettable object goes back
        /// to how the loop starts. Called before the Disciple is moved to the wake point.
        /// </summary>
        void WakeReset();
    }
}
