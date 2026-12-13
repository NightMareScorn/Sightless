namespace Sightless.Enemies
{
    /// <summary>
    /// Saber Bandit (GDD 5.6): 70 health (GDD v2.2: a Counter and a full three-hit combo kill it), a combo of one or two
    /// Saber slashes answered by Parry facing it.
    /// Everything is the shared <see cref="RhythmEnemy"/> behaviour: Perfect → Stagger 1.0 s and the rest of
    /// the combo is dropped; Partial on the last slash → Opening 0.6 s.
    /// </summary>
    public sealed class SaberBandit : RhythmEnemy
    {
    }
}
