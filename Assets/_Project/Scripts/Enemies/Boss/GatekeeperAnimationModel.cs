using System.Collections.Generic;
using Sightless.Core;

namespace Sightless.Enemies
{
    /// <summary>One hit as the animation sees it: the wind-up from the combo's Tell 1, the strip's first frame, and T.</summary>
    public readonly struct GatekeeperAttackWindow
    {
        /// <summary>Tell 1 of the combo.</summary>
        public readonly double TellStart;
        /// <summary>T: the hit lands.</summary>
        public readonly double ActiveTime;
        /// <summary>Which hit (its clip).</summary>
        public readonly GatekeeperHit Kind;

        /// <summary>Creates a window.</summary>
        public GatekeeperAttackWindow(double tellStart, double activeTime, GatekeeperHit kind)
        {
            TellStart = tellStart;
            ActiveTime = activeTime;
            Kind = kind;
        }

        /// <summary>First frame of the strip: T for a blade, Tell 2 for thrown darts (they leave the hand then).</summary>
        public double AttackStart => Kind == GatekeeperHit.Darts ? ActiveTime - GatekeeperTimings.TELL2_SECONDS : ActiveTime;
    }

    /// <summary>Lengths (s) of the boss clips at their own frame rate.</summary>
    public struct GatekeeperClipLengths
    {
        public double Idle, Walk, Backstep, Block, Slash, Thrust, Heavy, Darts, Stagger;
        /// <summary>Frames in the Darts strip: it is stretched so frame 1 begins at T.</summary>
        public int DartsFrames;
        /// <summary>Seconds the last frame of a strip is held (the Opening shows it for longer).</summary>
        public double Hold;
        /// <summary>Seconds the first frame of the Heavy (the blade in the floor) shows before the blade is lifted.</summary>
        public double HeavyImpact;
    }

    /// <summary>What to show: a state of the boss controller and where in its clip (0 start, 1 end, held).</summary>
    public readonly struct GatekeeperPose
    {
        /// <summary>The state.</summary>
        public readonly GatekeeperAnim State;
        /// <summary>Position in its clip.</summary>
        public readonly float Normalized;

        /// <summary>Creates a pose.</summary>
        public GatekeeperPose(GatekeeperAnim state, float normalized)
        {
            State = state;
            Normalized = normalized;
        }

        /// <inheritdoc />
        public override string ToString() => $"{State} {Normalized:0.###}";
    }

    /// <summary>
    /// Which Gatekeeper clip shows at a time, from the combat timing only (plain C#; the animation follows the code, ART-09 /
    /// DEV-15). The Heavy looks like the other blows until T; from T its first frame, the blade in the floor, is held
    /// <see cref="GatekeeperClipLengths.HeavyImpact"/> long so the eye can tell what it was (AUD-06 fix). A Perfect Dodge
    /// staggers the boss at the press, before T: the chop lands first, then the Stagger shows (the combat window is unchanged).
    /// Priority: Stagger (a flinch too), the strip of a hit (held a moment after it, and to the end of an Opening), Block
    /// after a guarded Strike, the wind-up (Tell, the same for every melee hit), Backstep, Walk, Idle.
    /// </summary>
    public static class GatekeeperAnimationModel
    {
        /// <summary>The clip a hit plays.</summary>
        public static GatekeeperAnim ClipOf(GatekeeperHit kind)
        {
            switch (kind)
            {
                case GatekeeperHit.Thrust: return GatekeeperAnim.Thrust;
                case GatekeeperHit.Heavy: return GatekeeperAnim.Heavy;
                case GatekeeperHit.Darts: return GatekeeperAnim.Darts;
                default: return GatekeeperAnim.Slash;
            }
        }

        private static double StripLength(GatekeeperHit kind, in GatekeeperClipLengths c)
        {
            switch (kind)
            {
                case GatekeeperHit.Thrust: return c.Thrust;
                case GatekeeperHit.Heavy: return c.HeavyImpact + c.Heavy * 0.5;
                case GatekeeperHit.Darts: return GatekeeperTimings.TELL2_SECONDS * (c.DartsFrames > 0 ? c.DartsFrames : 1);
                default: return c.Slash;
            }
        }

        /// <summary>End of the strip of <paramref name="w"/>.</summary>
        public static double AttackEnd(in GatekeeperAttackWindow w, in GatekeeperClipLengths c) =>
            w.AttackStart + StripLength(w.Kind, c);

        /// <summary>The Heavy strip <paramref name="elapsed"/> seconds in: the impact frame, then the lift (the second of two).</summary>
        private static GatekeeperPose HeavyPose(double elapsed, in GatekeeperClipLengths c) =>
            new GatekeeperPose(GatekeeperAnim.Heavy, elapsed < c.HeavyImpact ? 0f : 1f);

        /// <summary>The pose at <paramref name="now"/>.</summary>
        /// <param name="attacks">Hits not cancelled (judged ones too: their strip plays out).</param>
        /// <param name="staggerStart">Start of the current or last Stagger / flinch (−∞ if none).</param>
        /// <param name="staggerEnd">Its end.</param>
        /// <param name="openingEnd">End of the current or last Opening (−∞ if none).</param>
        /// <param name="guardedAt">Time of the last guarded Strike (−∞ if none).</param>
        /// <param name="blockSeconds">How long Block shows.</param>
        /// <param name="step">The scripted step under way, or null.</param>
        /// <param name="moving">True while it walks.</param>
        /// <param name="loops">Phase of the looping clips.</param>
        /// <param name="c">Clip lengths.</param>
        /// <param name="heavyDodgedAt">Start of the Stagger given by a Perfect Dodge of the Heavy (−∞ if none).</param>
        public static GatekeeperPose Evaluate(double now, IReadOnlyList<GatekeeperAttackWindow> attacks, double staggerStart,
            double staggerEnd, double openingEnd, double guardedAt, double blockSeconds, GatekeeperStep? step, bool moving,
            LoopClock loops, in GatekeeperClipLengths c, double heavyDodgedAt = double.NegativeInfinity)
        {
            if (now >= staggerStart && now < staggerEnd)
            {
                double shown = staggerStart;
                if (heavyDodgedAt == staggerStart)
                {
                    if (now < staggerStart + c.HeavyImpact) return HeavyPose(now - staggerStart, c);
                    shown += c.HeavyImpact;
                }
                return new GatekeeperPose(GatekeeperAnim.Stagger,
                    EnemyAnimationModel.Fit(now - shown, c.Stagger, staggerEnd - shown));
            }

            double lastEnd = double.NegativeInfinity;
            GatekeeperAttackWindow? lastWindow = null;
            int attacking = -1, telling = -1;
            for (int i = 0; i < attacks.Count; i++)
            {
                GatekeeperAttackWindow w = attacks[i];
                double end = AttackEnd(w, c);
                if (now >= w.AttackStart && now < end)
                {
                    if (attacking < 0 || w.AttackStart > attacks[attacking].AttackStart) attacking = i;
                }
                else if (now >= w.TellStart && now < w.AttackStart)
                {
                    if (telling < 0 || w.AttackStart < attacks[telling].AttackStart) telling = i;
                }
                if (end <= now && end > lastEnd)
                {
                    lastEnd = end;
                    lastWindow = w;
                }
            }

            if (attacking >= 0)
            {
                GatekeeperAttackWindow w = attacks[attacking];
                if (w.Kind == GatekeeperHit.Heavy) return HeavyPose(now - w.AttackStart, c);
                double length = AttackEnd(w, c) - w.AttackStart;
                return new GatekeeperPose(ClipOf(w.Kind),
                    length > 1e-6 ? (float)System.Math.Min(1.0, (now - w.AttackStart) / length) : 1f);
            }
            if (now >= guardedAt && now < guardedAt + blockSeconds)
                return new GatekeeperPose(GatekeeperAnim.Block, EnemyAnimationModel.Fit(now - guardedAt, c.Block, blockSeconds));
            if (telling >= 0)
            {
                GatekeeperAttackWindow w = attacks[telling];
                double length = w.AttackStart - w.TellStart;
                return new GatekeeperPose(GatekeeperAnim.Tell,
                    length > 1e-6 ? (float)System.Math.Min(1.0, System.Math.Max(0.0, (now - w.TellStart) / length)) : 1f);
            }
            if (lastWindow.HasValue && now < System.Math.Max(lastEnd + c.Hold, openingEnd))
                return new GatekeeperPose(ClipOf(lastWindow.Value.Kind), 1f); // the last frame, held

            if (step.HasValue && now >= step.Value.Start && now < step.Value.Start + step.Value.Seconds)
            {
                if (step.Value.Kind == GatekeeperStepKind.Backstep)
                    return new GatekeeperPose(GatekeeperAnim.Backstep,
                        EnemyAnimationModel.Fit(now - step.Value.Start, c.Backstep, step.Value.Seconds));
                moving = true;
            }
            GatekeeperAnim loop = moving ? GatekeeperAnim.Walk : GatekeeperAnim.Idle;
            double start = loops.StartOf((int)loop, now);
            return new GatekeeperPose(loop, EnemyAnimationModel.Loop(now - start, moving ? c.Walk : c.Idle));
        }
    }
}
