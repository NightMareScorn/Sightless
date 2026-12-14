using System.Collections.Generic;
using Sightless.Combat;

namespace Sightless.Enemies
{
    /// <summary>What one frame of <see cref="EnemyTurns.Step"/> did.</summary>
    public enum EnemyTurnStep
    {
        /// <summary>Nothing to do yet (not due, or another enemy's turn).</summary>
        Waiting,
        /// <summary>A combo was planned into the output list.</summary>
        Planned,
        /// <summary>The player is beyond the attack's maximum range: the enemy skips its turn (T2) and leaves the turns.</summary>
        OutOfRange,
    }

    /// <summary>
    /// One frame of a standing enemy's attack planning (GDD 5.6), as plain C# so the turn logic of several enemies can
    /// be tested without a scene. Used by <see cref="RhythmEnemy"/> every frame it is not staggered.
    /// <list type="bullet">
    /// <item>No attack turns: the enemy follows its own rhythm (<see cref="ComboPlanner.TryPlanCombo"/>).</item>
    /// <item>Attack turns: the enemy joins the turns once its first combo is due (so the first delay after a spawn is
    /// kept) and leaves them while the player is out of range. With two or more engaged enemies it attacks whenever the
    /// <see cref="AttackTokenScheduler"/> gives it a turn, not on its own rhythm (U1); alone it asks only when its own
    /// rhythm says so.</item>
    /// </list>
    /// </summary>
    public static class EnemyTurns
    {
        /// <summary>Runs one frame for <paramref name="enemy"/>. Planned hits are added to <paramref name="output"/>.</summary>
        /// <param name="turns">The room's attack turns, or null when they are off.</param>
        /// <param name="enemy">The enemy (identity key in the turns).</param>
        /// <param name="planner">Its rhythm.</param>
        /// <param name="now">Game-clock now (s).</param>
        /// <param name="scheduleAhead">Planning lookahead before Tell 1 (s).</param>
        /// <param name="playerWithinRange">False when the enemy may not start its attack now (player out of reach, beyond a
        /// thrown attack's range, or the enemy's AI says no; DEV-25).</param>
        /// <param name="output">Receives the hits of a planned combo.</param>
        public static EnemyTurnStep Step(AttackTokenScheduler turns, object enemy, ComboPlanner planner, double now,
            double scheduleAhead, bool playerWithinRange, List<PlannedAttack> output)
        {
            if (turns == null)
            {
                if (!playerWithinRange) return planner.IsDue(now) ? EnemyTurnStep.OutOfRange : EnemyTurnStep.Waiting;
                return planner.TryPlanCombo(now, output) ? EnemyTurnStep.Planned : EnemyTurnStep.Waiting;
            }

            if (turns.IsHolding(enemy, now)) return EnemyTurnStep.Waiting; // its combo is still coming

            bool engaged = turns.IsEngaged(enemy);
            if (!playerWithinRange)
            {
                if (!engaged && !planner.IsDue(now)) return EnemyTurnStep.Waiting;
                turns.Disengage(enemy, now); // skips its turn; the others get a new block without it
                return EnemyTurnStep.OutOfRange;
            }

            if (!engaged)
            {
                if (!planner.IsDue(now)) return EnemyTurnStep.Waiting; // first delay after a spawn
                turns.Engage(enemy);
            }

            if (!turns.DecidesTurns && !planner.IsDue(now)) return EnemyTurnStep.Waiting; // alone: own rhythm
            if (!turns.TryTake(enemy, now, planner.DesiredTell1, scheduleAhead, out double tell1)) return EnemyTurnStep.Waiting;
            turns.Hold(enemy, planner.PlanComboAt(tell1, output));
            return EnemyTurnStep.Planned;
        }
    }
}
