namespace Sightless.Player
{
    /// <summary>The teapot (GDD 2.6, 5.4; DEV-14 spec D) as a pure rule: one more Tea charge for good, and one more now.</summary>
    public static class TeaUpgrade
    {
        /// <summary>Raises the maximum by one (2 → 3) and the charges left by one, never above the new maximum.</summary>
        public static void Apply(PlayerHealthModel health)
        {
            if (health == null) return;
            health.SetMaxTeaCharges(health.MaxTeaCharges + 1);
            health.SetTeaCharges(health.TeaCharges + 1);
        }
    }
}
