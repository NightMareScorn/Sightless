using System.Collections.Generic;
using Sightless.Core;

namespace Sightless.Enemies
{
    /// <summary>Animator states of an enemy (ART-05). The value is the controller's <c>State</c> parameter.</summary>
    public enum EnemyAnim
    {
        Idle = 0,
        Walk = 1,
        Tell = 2,
        Attack = 3,
        Recovery = 4,
        Hurt = 5,
        Stagger = 6,
        Death = 7,
    }

    /// <summary>Animator states of the Gatekeeper boss (ART-09). The value is the controller's <c>State</c> parameter.</summary>
    public enum GatekeeperAnim
    {
        Idle = 0,
        Walk = 1,
        Backstep = 2,
        Block = 3,
        Tell = 4,
        Slash = 5,
        Thrust = 6,
        Heavy = 7,
        Darts = 8,
        Stagger = 9,
        Death = 10,
    }

    /// <summary>
    /// When one attack is drawn (game clock, seconds): the wind-up from its combo's Tell 1 (<see cref="TellStart"/>), the
    /// attack strip's first frame (<see cref="AttackStart"/>: T, or its Tell 2 for a thrown attack) and T itself.
    /// </summary>
    public readonly struct AttackWindow
    {
        /// <summary>Tell 1 of the combo (T − lead).</summary>
        public readonly double TellStart;
        /// <summary>First frame of the attack strip.</summary>
        public readonly double AttackStart;
        /// <summary>T: the hit lands (centre of the Perfect window).</summary>
        public readonly double ActiveTime;

        /// <summary>Creates a window.</summary>
        public AttackWindow(double tellStart, double attackStart, double activeTime)
        {
            TellStart = tellStart;
            AttackStart = attackStart;
            ActiveTime = activeTime;
        }
    }

    /// <summary>Lengths (s) of the enemy's clips at their own frame rate, and their frame counts where timing needs them.</summary>
    public struct EnemyClipLengths
    {
        public double Idle, Walk, Attack, Recovery, Hurt, Stagger;
        /// <summary>Frames in the attack strip.</summary>
        public int AttackFrames;
    }

    /// <summary>What to show: a state and where in its clip (0 = first frame, 1 = end, held).</summary>
    public readonly struct EnemyPose
    {
        public readonly EnemyAnim State;
        public readonly float Normalized;

        public EnemyPose(EnemyAnim state, float normalized)
        {
            State = state;
            Normalized = normalized;
        }

        public override string ToString() => $"{State} {Normalized:0.###}";
    }

    /// <summary>
    /// ART-05: which clip an enemy shows at a time and how far into it, from the combat timing only (plain C#, tested
    /// with numbers). The animation follows the code, never the other way round:
    /// <list type="bullet">
    /// <item><b>Tell</b> starts exactly at Tell 1 and is stretched over the whole wind-up to the attack's first frame.</item>
    /// <item><b>Attack</b>: a struck attack starts its first frame at T; a thrown one releases on frame 0 at Tell 2 and
    /// its strip is timed so frame 1 begins at T. The other frames run at the clip's own rate.</item>
    /// <item><b>Recovery</b> after the attack strip: its clip once, held for the rest of an Opening.</item>
    /// <item><b>Stagger</b> from the Stagger's start, held to its end; <b>Hurt</b> once after a damaging Strike, only for an
    /// enemy that plays it (<see cref="HurtStart"/>: not ordinary enemies, DEV-26).</item>
    /// <item>A clip longer than the code's window is sped up to fit; a shorter one holds its last frame.</item>
    /// </list>
    /// Priority: Hurt, Stagger, Attack, Tell, Recovery, Walk, Idle. Death is drawn by a separate body (the enemy object is
    /// switched off when it dies).
    /// </summary>
    public static class EnemyAnimationModel
    {
        /// <summary>
        /// Start of the Hurt clip after a hit (DEV-26 E): only for an enemy that plays it (<paramref name="playsHurt"/>; the
        /// boss later) and only for a hit that removed health and did not kill. Otherwise <paramref name="previous"/> is kept:
        /// ordinary enemies never play Hurt, so nothing hides their wind-up (they flush red instead, <see cref="HurtFlash"/>).
        /// </summary>
        public static double HurtStart(bool playsHurt, in Sightless.Combat.StrikeOutcome outcome, double now, double previous) =>
            playsHurt && outcome.Damage > 0 && !outcome.Killed ? now : previous;

        /// <summary>Seconds per attack frame: fitted so frame 1 begins at T when the strip starts before T.</summary>
        public static double AttackSecondsPerFrame(in AttackWindow w, in EnemyClipLengths clips)
        {
            int frames = clips.AttackFrames > 0 ? clips.AttackFrames : 1;
            double lead = w.ActiveTime - w.AttackStart;
            return lead > 1e-6 ? lead : clips.Attack / frames;
        }

        /// <summary>End of the attack strip of <paramref name="w"/>.</summary>
        public static double AttackEnd(in AttackWindow w, in EnemyClipLengths clips) =>
            w.AttackStart + AttackSecondsPerFrame(w, clips) * (clips.AttackFrames > 0 ? clips.AttackFrames : 1);

        /// <summary>The pose at <paramref name="now"/>.</summary>
        /// <param name="now">Game clock.</param>
        /// <param name="attacks">Attacks not cancelled (judged ones too: their strip plays out).</param>
        /// <param name="previewTell">A Tell 1 preview (no attack) as a window whose AttackStart ends the wind-up, or null.</param>
        /// <param name="staggerStart">Start of the current or last Stagger (−∞ if none).</param>
        /// <param name="staggerEnd">Its end.</param>
        /// <param name="openingEnd">End of the current or last Opening (−∞ if none).</param>
        /// <param name="hurtAt">Time of the last damaging Strike (−∞ if none).</param>
        /// <param name="moving">True while the body moves (an entrance).</param>
        /// <param name="loopStart">When the current looping state (Idle / Walk) was entered.</param>
        /// <param name="clips">Clip lengths.</param>
        public static EnemyPose Evaluate(double now, IReadOnlyList<AttackWindow> attacks, AttackWindow? previewTell,
            double staggerStart, double staggerEnd, double openingEnd, double hurtAt, bool moving, double loopStart,
            in EnemyClipLengths clips)
        {
            if (now >= hurtAt && now < hurtAt + clips.Hurt)
                return new EnemyPose(EnemyAnim.Hurt, Fit(now - hurtAt, clips.Hurt, clips.Hurt));
            if (now >= staggerStart && now < staggerEnd)
                return new EnemyPose(EnemyAnim.Stagger, Fit(now - staggerStart, clips.Stagger, staggerEnd - staggerStart));

            double lastEnd = double.NegativeInfinity;
            int attacking = -1, telling = -1;
            for (int i = 0; i < attacks.Count; i++)
            {
                AttackWindow w = attacks[i];
                double end = AttackEnd(w, clips);
                if (now >= w.AttackStart && now < end)
                {
                    if (attacking < 0 || w.AttackStart > attacks[attacking].AttackStart) attacking = i;
                }
                else if (now >= w.TellStart && now < w.AttackStart)
                {
                    if (telling < 0 || w.AttackStart < attacks[telling].AttackStart) telling = i;
                }
                if (end <= now && end > lastEnd) lastEnd = end;
            }

            if (attacking >= 0)
            {
                AttackWindow w = attacks[attacking];
                double length = AttackEnd(w, clips) - w.AttackStart;
                return new EnemyPose(EnemyAnim.Attack, Clamp01((now - w.AttackStart) / length));
            }
            if (telling >= 0) return TellPose(now, attacks[telling]);
            if (previewTell.HasValue && now >= previewTell.Value.TellStart && now < previewTell.Value.AttackStart)
                return TellPose(now, previewTell.Value);

            if (!double.IsNegativeInfinity(lastEnd))
            {
                double recoveryEnd = System.Math.Max(lastEnd + clips.Recovery, openingEnd);
                if (now < recoveryEnd)
                    return new EnemyPose(EnemyAnim.Recovery, Fit(now - lastEnd, clips.Recovery, recoveryEnd - lastEnd));
            }

            EnemyAnim loop = moving ? EnemyAnim.Walk : EnemyAnim.Idle;
            double loopLength = moving ? clips.Walk : clips.Idle;
            return new EnemyPose(loop, Loop(now - loopStart, loopLength));
        }

        /// <summary>
        /// <see cref="Evaluate(double, IReadOnlyList{AttackWindow}, AttackWindow?, double, double, double, double, bool, double, in EnemyClipLengths)"/>
        /// with each loop (Idle, Walk) timed by <paramref name="loops"/>: a loop keeps its phase across a short gap and
        /// starts from frame 0 only after a longer one. Call once per frame; the state shown is the one returned.
        /// </summary>
        public static EnemyPose Evaluate(double now, IReadOnlyList<AttackWindow> attacks, AttackWindow? previewTell,
            double staggerStart, double staggerEnd, double openingEnd, double hurtAt, bool moving, LoopClock loops,
            in EnemyClipLengths clips)
        {
            EnemyPose pose = Evaluate(now, attacks, previewTell, staggerStart, staggerEnd, openingEnd, hurtAt, moving, now,
                clips);
            if (pose.State != EnemyAnim.Idle && pose.State != EnemyAnim.Walk) return pose;
            double start = loops.StartOf((int)pose.State, now);
            return new EnemyPose(pose.State, Loop(now - start, pose.State == EnemyAnim.Walk ? clips.Walk : clips.Idle));
        }

        private static EnemyPose TellPose(double now, in AttackWindow w)
        {
            double length = w.AttackStart - w.TellStart;
            return new EnemyPose(EnemyAnim.Tell, length > 1e-6 ? Clamp01((now - w.TellStart) / length) : 1f);
        }

        /// <summary>
        /// Progress of a one-shot clip of <paramref name="clipLength"/> in a window of <paramref name="window"/>: at its
        /// own rate when it fits (then its last frame is held), sped up to end with the window when it does not.
        /// </summary>
        public static float Fit(double elapsed, double clipLength, double window)
        {
            double length = window > 1e-6 ? System.Math.Min(clipLength, window) : clipLength;
            return length > 1e-6 ? Clamp01(elapsed / length) : 1f;
        }

        /// <summary>Phase (0..1) of a looping clip <paramref name="elapsed"/> seconds after it started.</summary>
        public static float Loop(double elapsed, double clipLength)
        {
            if (clipLength <= 1e-6 || elapsed <= 0.0) return 0f;
            double cycles = elapsed / clipLength;
            return (float)(cycles - System.Math.Floor(cycles));
        }

        private static float Clamp01(double v) => v <= 0.0 ? 0f : v >= 1.0 ? 1f : (float)v;
    }
}
