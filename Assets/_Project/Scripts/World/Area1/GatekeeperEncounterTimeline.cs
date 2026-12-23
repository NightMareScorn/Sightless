namespace Sightless.World
{
    /// <summary>Where the Gatekeeper encounter is.</summary>
    public enum EncounterStage
    {
        /// <summary>Before the door was used (or after a dream reset).</summary>
        Idle = 0,
        /// <summary>The screen darkens (0.3 s).</summary>
        FadeOut = 1,
        /// <summary>The cut is done: the screen lightens (0.3 s).</summary>
        FadeIn = 2,
        /// <summary>Light again: the fight starts in 1.0 s.</summary>
        Settling = 3,
        /// <summary>The fight is on.</summary>
        Fighting = 4,
        /// <summary>The boss is dead: 1.5 s before the screen darkens.</summary>
        BossDown = 5,
        /// <summary>The screen darkens to black (1.0 s).</summary>
        DeathFade = 6,
        /// <summary>Black: the next scene loads (or the text, and R).</summary>
        Over = 7,
    }

    /// <summary>What a <see cref="GatekeeperEncounterTimeline.Tick"/> passed.</summary>
    public enum EncounterEvent
    {
        /// <summary>Nothing new.</summary>
        None = 0,
        /// <summary>The screen is black: move the Disciple and the boss, close the door. Once.</summary>
        Cut = 1,
        /// <summary>The fight starts: the boss may attack, the health bar shows. Once.</summary>
        FightStart = 2,
        /// <summary>The death fade is done: load the next scene (or show the text). Once.</summary>
        Over = 3,
        /// <summary>The arena has lightened and the settling delay begins. Once per attempt.</summary>
        SettlingStarted = 4,
    }

    /// <summary>
    /// The order of things of the Gatekeeper encounter (DEV-15 §1, §4) as plain C# on any clock: E at the door → fade 0.3 s →
    /// <see cref="EncounterEvent.Cut"/> → fade in 0.3 s → 1.0 s → <see cref="EncounterEvent.FightStart"/>; when the boss dies:
    /// 1.5 s → fade to black 1.0 s → <see cref="EncounterEvent.Over"/>.
    /// </summary>
    public sealed class GatekeeperEncounterTimeline
    {
        private double _stageStart;

        /// <summary>Creates a timeline with the design times.</summary>
        public GatekeeperEncounterTimeline(double fadeOut = 0.3, double fadeIn = 0.3, double startDelay = 1.0,
            double deathHold = 1.5, double deathFade = 1.0)
        {
            FadeOut = fadeOut;
            FadeIn = fadeIn;
            StartDelay = startDelay;
            DeathHold = deathHold;
            DeathFade = deathFade;
        }

        /// <summary>Darkening (s).</summary>
        public double FadeOut { get; }
        /// <summary>Lightening (s).</summary>
        public double FadeIn { get; }
        /// <summary>From light to the start of the fight (s).</summary>
        public double StartDelay { get; }
        /// <summary>From the boss's death to the fade (s).</summary>
        public double DeathHold { get; }
        /// <summary>The fade to black after the death (s).</summary>
        public double DeathFade { get; }

        /// <summary>The stage.</summary>
        public EncounterStage Stage { get; private set; }

        /// <summary>True while the screen is fading around the cut: the Disciple's controls are locked.</summary>
        public bool LocksControls => Stage == EncounterStage.FadeOut || Stage == EncounterStage.FadeIn
            || Stage >= EncounterStage.BossDown;

        /// <summary>E at the door at <paramref name="now"/>. False (nothing happens) unless idle.</summary>
        public bool Enter(double now)
        {
            if (Stage != EncounterStage.Idle) return false;
            Go(EncounterStage.FadeOut, now);
            return true;
        }

        /// <summary>The boss died at <paramref name="now"/>. Only while the fight is on.</summary>
        public bool BossDied(double now)
        {
            if (Stage != EncounterStage.Fighting && Stage != EncounterStage.Settling) return false;
            Go(EncounterStage.BossDown, now);
            return true;
        }

        /// <summary>Back to the start of a loop (the dream wake).</summary>
        public void Reset() => Stage = EncounterStage.Idle;

        /// <summary>Advances to <paramref name="now"/>; at most one event per call.</summary>
        public EncounterEvent Tick(double now)
        {
            double t = now - _stageStart;
            switch (Stage)
            {
                case EncounterStage.FadeOut when t >= FadeOut - 1e-9:
                    Go(EncounterStage.FadeIn, now);
                    return EncounterEvent.Cut;
                case EncounterStage.FadeIn when t >= FadeIn - 1e-9:
                    Go(EncounterStage.Settling, now);
                    return EncounterEvent.SettlingStarted;
                case EncounterStage.Settling when t >= StartDelay - 1e-9:
                    Go(EncounterStage.Fighting, now);
                    return EncounterEvent.FightStart;
                case EncounterStage.BossDown when t >= DeathHold - 1e-9:
                    Go(EncounterStage.DeathFade, now);
                    return EncounterEvent.None;
                case EncounterStage.DeathFade when t >= DeathFade - 1e-9:
                    Go(EncounterStage.Over, now);
                    return EncounterEvent.Over;
                default:
                    return EncounterEvent.None;
            }
        }

        /// <summary>Darkness at <paramref name="now"/>, 0..1.</summary>
        public float Darkness(double now)
        {
            double t = now - _stageStart;
            switch (Stage)
            {
                case EncounterStage.FadeOut: return FadeOut <= 0.0 ? 1f : (float)System.Math.Min(1.0, t / FadeOut);
                case EncounterStage.FadeIn: return FadeIn <= 0.0 ? 0f : (float)System.Math.Max(0.0, 1.0 - t / FadeIn);
                case EncounterStage.DeathFade: return DeathFade <= 0.0 ? 1f : (float)System.Math.Min(1.0, t / DeathFade);
                case EncounterStage.Over: return 1f;
                default: return 0f;
            }
        }

        private void Go(EncounterStage stage, double now)
        {
            Stage = stage;
            _stageStart = now;
        }
    }
}
