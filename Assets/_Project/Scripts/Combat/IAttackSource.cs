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

        /// <summary>
        /// The asset of one attack this source registered, for a source that mixes attacks in one combo (the Gatekeeper,
        /// DEV-15). Default: <see cref="Attack"/>. <paramref name="attack"/> may be null (a Whiff).
        /// </summary>
        AttackDefinition AttackOf(IncomingAttack attack) => Attack;

        /// <summary>
        /// Would <paramref name="attack"/> reach a player whose body centre is at <paramref name="playerX"/>? Used to
        /// judge a press at once with a position other than the current one (the Dodge: where the roll will be at T,
        /// DEV-07 T7).
        /// </summary>
        bool IsInReachAt(IncomingAttack attack, float playerX);

        /// <summary>
        /// <see cref="IsInReachAt"/> with its numbers (distance, reach), for the debug readout of a Dodge (DEV-07 U2).
        /// <see cref="ReachReport.InReach"/> always equals <see cref="IsInReachAt"/>.
        /// </summary>
        ReachReport ReachAt(IncomingAttack attack, float playerX);
    }
}
