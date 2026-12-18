using Sightless.Combat;

namespace Sightless.Player
{
    /// <summary>
    /// The one-shot combat actions the Disciple's Animator plays over locomotion (ART-14). The value is the Animator int
    /// <see cref="PlayerAnimationDriver.ACTION"/>; <see cref="None"/> hands the sprite back to Idle / Run / Jump.
    /// </summary>
    public enum DiscipleAction
    {
        /// <summary>Locomotion.</summary>
        None = 0,
        /// <summary>Ground combo hit 1 (also the air Strike).</summary>
        Strike1 = 1,
        /// <summary>Ground combo hit 2.</summary>
        Strike2 = 2,
        /// <summary>Ground combo hit 3.</summary>
        Strike3 = 3,
        /// <summary>The Counter.</summary>
        Counter = 4,
        /// <summary>A ground roll.</summary>
        Roll = 5,
        /// <summary>Parry pressed (also an early or empty press).</summary>
        ParryStance = 6,
        /// <summary>A Perfect or Partial Parry.</summary>
        ParrySuccess = 7,
        /// <summary>Hit by an attack, spikes or a pit.</summary>
        Hurt = 8,
        /// <summary>Drinking Tea.</summary>
        Heal = 9,
        /// <summary>Dead: the last frame holds.</summary>
        Death = 10,
    }

    /// <summary>What <see cref="DiscipleActionSelector"/> looks at. Built by <see cref="PlayerAnimationDriver"/> each frame.</summary>
    public struct DiscipleActionInput
    {
        /// <summary>Dying (until the respawn or the black screen).</summary>
        public bool Dead;
        /// <summary>The hurt reaction is still running.</summary>
        public bool Hurt;
        /// <summary>Phase of the Strike in progress.</summary>
        public StrikePhase StrikePhase;
        /// <summary>Kind of the Strike in progress.</summary>
        public StrikeKind StrikeKind;
        /// <summary>Ground combo hit 0..2 of the Strike in progress.</summary>
        public int ComboIndex;
        /// <summary>The Parry-success reaction is still running.</summary>
        public bool ParrySuccess;
        /// <summary>The Parry stance is still held.</summary>
        public bool ParryStance;
        /// <summary>Standing and drinking Tea.</summary>
        public bool Healing;
        /// <summary>In a ground roll (an air-dash keeps the jump pose).</summary>
        public bool Rolling;
    }

    /// <summary>
    /// ART-14 priority: death, hurt, counter / strike, Parry success, Parry stance, heal, roll, locomotion. Pure, so the
    /// order is tested without a scene.
    /// </summary>
    public static class DiscipleActionSelector
    {
        /// <summary>The action to play for <paramref name="s"/>.</summary>
        public static DiscipleAction Select(in DiscipleActionInput s)
        {
            if (s.Dead) return DiscipleAction.Death;
            if (s.Hurt) return DiscipleAction.Hurt;
            if (s.StrikePhase != StrikePhase.Idle) return ForStrike(s.StrikeKind, s.ComboIndex);
            if (s.ParrySuccess) return DiscipleAction.ParrySuccess;
            if (s.ParryStance) return DiscipleAction.ParryStance;
            if (s.Healing) return DiscipleAction.Heal;
            if (s.Rolling) return DiscipleAction.Roll;
            return DiscipleAction.None;
        }

        /// <summary>Counter for a Counter, strike 1 for the air Strike (same frame data shape), else the combo hit.</summary>
        public static DiscipleAction ForStrike(StrikeKind kind, int comboIndex)
        {
            if (kind == StrikeKind.Counter) return DiscipleAction.Counter;
            if (kind == StrikeKind.Air) return DiscipleAction.Strike1;
            switch (comboIndex)
            {
                case 1: return DiscipleAction.Strike2;
                case 2: return DiscipleAction.Strike3;
                default: return DiscipleAction.Strike1;
            }
        }

        /// <summary>The Animator state (and clip suffix) name of <paramref name="action"/>, e.g. "ParryStance".</summary>
        public static string StateName(DiscipleAction action) => action.ToString();
    }
}
