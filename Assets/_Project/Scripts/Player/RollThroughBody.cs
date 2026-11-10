using UnityEngine;

namespace Sightless.Player
{
    /// <summary>
    /// Marks a solid (non-trigger) Collider2D on the same GameObject, typically an enemy
    /// body, that blocks the Disciple's movement except while rolling (GDD 2.2: the roll
    /// passes through enemies). Air-dash does not pass through. Read by
    /// <see cref="Physics2DBoxCaster"/>; carries no data.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RollThroughBody : MonoBehaviour
    {
    }
}
