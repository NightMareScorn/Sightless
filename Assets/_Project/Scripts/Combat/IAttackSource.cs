namespace Sightless.Combat
{
    /// <summary>
    /// Implemented by the source object of a registered attack (the enemy), so listeners of a judgement can
    /// reach the attack's asset, e.g. for its own result sounds (<see cref="AttackDefinition.OwnResultClips"/>).
    /// </summary>
    public interface IAttackSource
    {
        /// <summary>The attack this source uses.</summary>
        AttackDefinition Attack { get; }
    }
}
