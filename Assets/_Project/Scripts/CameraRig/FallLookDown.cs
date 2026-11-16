namespace Sightless.CameraRig
{
    /// <summary>
    /// Look-down while falling (GDD 2.10, user decision 17/11), pure. Not part of the Dead Cells
    /// reference: there the player peeks with the right stick, and this game has no gamepad.
    /// While the Disciple is falling below the ground last stood on (off a ledge, through a one-way
    /// platform), the camera target is lowered so the landing spot comes into view. A jump on flat
    /// ground never triggers it, because the feet never go below that ground. The follow camera's
    /// own spring smooths the change.
    /// </summary>
    public sealed class FallLookDown
    {
        private float _groundY;
        private bool _hasGround;

        /// <summary>Forgets the last ground (camera cut, respawn).</summary>
        public void Reset(float feetY)
        {
            _groundY = feetY;
            _hasGround = true;
        }

        /// <summary>
        /// Returns the vertical offset to add to the camera target this frame: −<paramref name="max"/>
        /// while falling more than <paramref name="trigger"/> below the last ground, else 0.
        /// </summary>
        /// <param name="feetY">The Disciple's feet height, u.</param>
        /// <param name="grounded">Standing on ground this frame.</param>
        /// <param name="velocityY">Vertical velocity, u/s.</param>
        /// <param name="max">Look-down depth, u.</param>
        /// <param name="trigger">Fall below the last ground that starts the look-down, u.</param>
        public float Step(float feetY, bool grounded, float velocityY, float max, float trigger)
        {
            if (!_hasGround || grounded) Reset(feetY);
            bool falling = !grounded && velocityY < 0f && feetY < _groundY - trigger;
            return falling ? -max : 0f;
        }
    }
}
