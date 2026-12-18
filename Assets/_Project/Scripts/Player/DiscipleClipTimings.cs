using System;
using Sightless.Combat;

namespace Sightless.Player
{
    /// <summary>
    /// ART-14: how long each frame of a combat clip shows, in seconds. The Strike clips follow the frame data of
    /// <see cref="StrikeFrameData"/> (Startup / Active / Recovery), so the blade frame is on screen while the hit is Active;
    /// the roll and the heal are spread over their gameplay time; the reactions use fixed 0.1 s frames. Used by
    /// PlayerAnimatorBuilder to key the clips and by the Prologue to find a frame of Death.
    /// </summary>
    public static class DiscipleClipTimings
    {
        /// <summary>Frames of a Parry stance / success / hurt (s).</summary>
        public const double REACTION_FRAME_SECONDS = 0.1;
        /// <summary>Frames of the death clip before the last one holds (s).</summary>
        public const double DEATH_FRAME_SECONDS = 0.25;
        /// <summary>Frames in each sheet, in order of <see cref="DiscipleAction"/> (None = 0).</summary>
        public static int FrameCount(DiscipleAction action)
        {
            switch (action)
            {
                case DiscipleAction.Strike1: return 3;
                case DiscipleAction.Strike2: return 3;
                case DiscipleAction.Strike3: return 4;
                case DiscipleAction.Counter: return 4;
                case DiscipleAction.Roll: return 4;
                case DiscipleAction.ParryStance: return 2;
                case DiscipleAction.ParrySuccess: return 2;
                case DiscipleAction.Hurt: return 2;
                case DiscipleAction.Heal: return 3;
                case DiscipleAction.Death: return 3;
                default: return 0;
            }
        }

        /// <summary>
        /// Seconds each frame of <paramref name="action"/> shows. Strike 3 splits its 7 Startup frames 4 + 3 and the
        /// Counter its 14 Recovery frames 7 + 7 (the extra frame of an odd count goes to the first half).
        /// </summary>
        /// <param name="strike">Frame data of the Strike (the clips read it so a retune moves the art with it).</param>
        /// <param name="rollSeconds">Roll duration (PlayerMovementConfig.RollDuration).</param>
        /// <param name="healSeconds">Time spent standing to drink (the Tea lock).</param>
        public static double[] FrameSeconds(DiscipleAction action, StrikeFrameData strike, double rollSeconds, double healSeconds)
        {
            if (strike == null) throw new ArgumentNullException(nameof(strike));
            switch (action)
            {
                case DiscipleAction.Strike1:
                    return Phases(strike, strike.Combo(0), splitStartup: false, splitRecovery: false);
                case DiscipleAction.Strike2:
                    return Phases(strike, strike.Combo(1), splitStartup: false, splitRecovery: false);
                case DiscipleAction.Strike3:
                    return Phases(strike, strike.Combo(2), splitStartup: true, splitRecovery: false);
                case DiscipleAction.Counter:
                    return Phases(strike, strike.Counter, splitStartup: false, splitRecovery: true);
                case DiscipleAction.Roll: return Even(4, rollSeconds);
                case DiscipleAction.Heal: return Even(3, healSeconds);
                case DiscipleAction.ParryStance:
                case DiscipleAction.ParrySuccess:
                case DiscipleAction.Hurt:
                    return new[] { REACTION_FRAME_SECONDS, REACTION_FRAME_SECONDS };
                case DiscipleAction.Death:
                    return new[] { DEATH_FRAME_SECONDS, DEATH_FRAME_SECONDS, DEATH_FRAME_SECONDS };
                default:
                    return new double[0];
            }
        }

        /// <summary>Time frame <paramref name="index"/> starts at.</summary>
        public static double FrameStart(double[] frameSeconds, int index)
        {
            double t = 0.0;
            for (int i = 0; i < index && i < frameSeconds.Length; i++) t += frameSeconds[i];
            return t;
        }

        /// <summary>Sum of the frame times: how long the clip plays before its last frame holds.</summary>
        public static double Total(double[] frameSeconds) => FrameStart(frameSeconds, frameSeconds.Length);

        private static double[] Even(int frames, double seconds)
        {
            var d = new double[frames];
            for (int i = 0; i < frames; i++) d[i] = seconds / frames;
            return d;
        }

        private static double[] Phases(StrikeFrameData data, StrikeMove move, bool splitStartup, bool splitRecovery)
        {
            double startup = data.Seconds(move.StartupFrames);
            double active = data.Seconds(move.ActiveFrames);
            double recovery = data.Seconds(move.RecoveryFrames);
            var list = new System.Collections.Generic.List<double>();
            if (splitStartup) AddHalves(list, move.StartupFrames, data); else list.Add(startup);
            list.Add(active);
            if (splitRecovery) AddHalves(list, move.RecoveryFrames, data); else list.Add(recovery);
            return list.ToArray();
        }

        private static void AddHalves(System.Collections.Generic.List<double> list, int frames, StrikeFrameData data)
        {
            int first = (frames + 1) / 2;
            list.Add(data.Seconds(first));
            list.Add(data.Seconds(frames - first));
        }
    }
}
