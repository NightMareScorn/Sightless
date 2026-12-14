namespace Sightless.Enemies
{
    /// <summary>
    /// Saber Bandit (GDD 5.6): 70 health (GDD v2.2: a Counter and a full three-hit combo kill it), combos of 1–3 Saber
    /// slashes 0.5 s apart (DEV-28) answered by Parry facing it.
    /// Everything is the shared <see cref="RhythmEnemy"/> behaviour: Perfect on the last slash → Stagger 1.0 s; Perfect on
    /// an earlier slash → blocked, the combo goes on; Partial on the last slash → Opening 0.6 s.
    /// </summary>
    public sealed class SaberBandit : RhythmEnemy
    {
    }
}
