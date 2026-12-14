namespace Sightless.Enemies
{
    /// <summary>
    /// Beside a <see cref="RhythmEnemy"/> (DEV-25): says whether the enemy may start an attack now, on top of its reach.
    /// The enemy finds it in Awake (GetComponent); without one it attacks whenever the player is in reach (the Prologue,
    /// the Combat Sandbox). <see cref="EnemyAi"/> is one: no attack while patrolling or with the player out of sight.
    /// </summary>
    public interface IEnemyAttackGate
    {
        /// <summary>False: the enemy asks for no turn this frame (as when the player is out of reach).</summary>
        bool MayStartAttack { get; }
    }
}
