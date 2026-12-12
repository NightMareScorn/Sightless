namespace Sightless.Prologue
{
    /// <summary>
    /// Animator states of the Elder and the Master (ART-05). The value is the controller's <c>State</c> parameter; the
    /// Master's controller has Idle and Talk only.
    /// </summary>
    public enum ElderAnim
    {
        Idle = 0,
        Talk = 1,
        Walk = 2,
        Pushed = 3,
        Fall = 4,
        /// <summary>Palm strike: clip built, no code state uses it yet.</summary>
        Palm = 5,
    }

    /// <summary>Lengths (s) of the Elder's clips at their own frame rate.</summary>
    public struct ElderClipLengths
    {
        public double Idle, Talk, Walk, Pushed, Fall;
    }

    /// <summary>What to show: a state, where in its clip (0..1, 1 = last frame held) and whether to flip the sprite.</summary>
    public readonly struct ElderPose
    {
        public readonly ElderAnim State;
        public readonly float Normalized;
        public readonly bool FlipX;

        public ElderPose(ElderAnim state, float normalized, bool flipX)
        {
            State = state;
            Normalized = normalized;
            FlipX = flipX;
        }

        public override string ToString() => $"{State} {Normalized:0.###} flip={FlipX}";
    }

    /// <summary>
    /// ART-05: which clip the Elder shows (plain C#). Priority: Fall (once, last frame held: lying, head to the left as
    /// drawn, so never flipped), Pushed (once over the push time, last frame held; facing away from the push), Walk while
    /// the follow model moves, Talk while an Elder line is up, Idle. The sprite is drawn facing right.
    /// </summary>
    public static class ElderAnimationModel
    {
        /// <summary>The pose at <paramref name="now"/> (Time.time).</summary>
        /// <param name="now">Time.time.</param>
        /// <param name="fallenAt">When the Elder fell (−∞ while standing).</param>
        /// <param name="pushedAt">Last push back (−∞ if none).</param>
        /// <param name="pushSeconds">How long a push back shows.</param>
        /// <param name="pushDirection">Way of the push (sign).</param>
        /// <param name="moving">The follow model is moving.</param>
        /// <param name="talking">An Elder line is up.</param>
        /// <param name="facing">The way the Elder faces (sign).</param>
        /// <param name="loopStart">When the current looping state was entered.</param>
        /// <param name="clips">Clip lengths.</param>
        public static ElderPose Evaluate(double now, double fallenAt, double pushedAt, double pushSeconds, int pushDirection,
            bool moving, bool talking, int facing, double loopStart, in ElderClipLengths clips)
        {
            if (!double.IsNegativeInfinity(fallenAt) && now >= fallenAt)
                return new ElderPose(ElderAnim.Fall, Fit(now - fallenAt, clips.Fall, clips.Fall), false);
            if (now >= pushedAt && now < pushedAt + pushSeconds)
                return new ElderPose(ElderAnim.Pushed, Fit(now - pushedAt, clips.Pushed, pushSeconds), pushDirection > 0);
            bool flip = facing < 0;
            if (moving) return new ElderPose(ElderAnim.Walk, Loop(now - loopStart, clips.Walk), flip);
            if (talking) return new ElderPose(ElderAnim.Talk, Loop(now - loopStart, clips.Talk), flip);
            return new ElderPose(ElderAnim.Idle, Loop(now - loopStart, clips.Idle), flip);
        }

        /// <summary>One-shot progress: own rate when it fits the window (last frame held), sped up to fit otherwise.</summary>
        public static float Fit(double elapsed, double clipLength, double window)
        {
            double length = window > 1e-6 ? System.Math.Min(clipLength, window) : clipLength;
            if (length <= 1e-6) return 1f;
            double v = elapsed / length;
            return v <= 0.0 ? 0f : v >= 1.0 ? 1f : (float)v;
        }

        /// <summary>Phase (0..1) of a looping clip.</summary>
        public static float Loop(double elapsed, double clipLength)
        {
            if (clipLength <= 1e-6 || elapsed <= 0.0) return 0f;
            double cycles = elapsed / clipLength;
            return (float)(cycles - System.Math.Floor(cycles));
        }
    }
}
