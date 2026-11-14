using UnityEngine;

namespace Sightless.Player
{
    /// <summary>
    /// Flips the Disciple's sprite to match <see cref="PlayerMotor.FacingDirection"/>.
    /// The source art faces right. Placeholder until the animator of ART-03 takes over.
    /// </summary>
    public sealed class PlayerFacingSprite : MonoBehaviour
    {
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private SpriteRenderer spriteRenderer;

        private void LateUpdate()
        {
            if (motor == null || spriteRenderer == null || !motor.enabled) return;
            spriteRenderer.flipX = motor.FacingDirection < 0;
        }
    }
}
