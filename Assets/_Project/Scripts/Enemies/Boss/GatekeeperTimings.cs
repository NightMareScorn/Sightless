using System;
using System.Collections.Generic;

namespace Sightless.Enemies
{
    /// <summary>A scripted step of the boss inside a combo (DEV-15 §2): drawn with the Backstep or Walk sprite.</summary>
    public enum GatekeeperStepKind
    {
        /// <summary>Back away from the player before a Darts hit that closes the combo (3 u, 0.25 s).</summary>
        Backstep = 0,
        /// <summary>Close in on the player after a Darts opener, before a melee hit (to 1.5 u, at most 0.3 s).</summary>
        Lunge = 1,
    }

    /// <summary>One scripted step: starts at <see cref="Start"/> (game clock) and lasts <see cref="Seconds"/>.</summary>
    public readonly struct GatekeeperStep
    {
        /// <summary>Kind.</summary>
        public readonly GatekeeperStepKind Kind;
        /// <summary>Start (game clock, s).</summary>
        public readonly double Start;
        /// <summary>Duration (s).</summary>
        public readonly double Seconds;

        /// <summary>Creates a step.</summary>
        public GatekeeperStep(GatekeeperStepKind kind, double start, double seconds)
        {
            Kind = kind;
            Start = start;
            Seconds = seconds;
        }
    }

    /// <summary>A combo laid out in time: its hits and the scripted steps between them.</summary>
    public sealed class GatekeeperCombo
    {
        /// <summary>The hits, opener first.</summary>
        public readonly List<PlannedAttack> Attacks = new List<PlannedAttack>();
        /// <summary>The backsteps and lunges.</summary>
        public readonly List<GatekeeperStep> Steps = new List<GatekeeperStep>();
        /// <summary>T of the last hit.</summary>
        public double LastActiveTime => Attacks.Count > 0 ? Attacks[Attacks.Count - 1].ActiveTime : double.NaN;
    }

    /// <summary>
    /// The Gatekeeper's times (DEV-15 §2), plain numbers so they are tested without a scene: Tell 1 → opener 1.1 s, Tell 2
    /// 0.25 s before each hit, the gap before each later hit by the type of that hit, the rest between combos 1.2 s (0.8 s
    /// under half health).
    /// </summary>
    public static class GatekeeperTimings
    {
        /// <summary>Tell 1 → T of the opener (s).</summary>
        public const double LEAD_SECONDS = 1.1;
        /// <summary>Tell 2 → T of each hit (s).</summary>
        public const double TELL2_SECONDS = 0.25;
        /// <summary>Gap before a Slash (s).</summary>
        public const double SLASH_GAP = 0.5;
        /// <summary>Gap before a Thrust (s).</summary>
        public const double THRUST_GAP = 0.6;
        /// <summary>Gap before a Heavy (s).</summary>
        public const double HEAVY_GAP = 0.6;
        /// <summary>Gap before a Darts hit that closes a combo (s): the boss backsteps first.</summary>
        public const double DARTS_LAST_GAP = 0.9;
        /// <summary>Gap before a melee hit after a Darts opener (s): the boss lunges first.</summary>
        public const double AFTER_DARTS_GAP = 0.9;
        /// <summary>Rest between two combos (s).</summary>
        public const double REST_SECONDS = 1.2;
        /// <summary>Rest between two combos under <see cref="LOW_HEALTH_FRACTION"/> (s).</summary>
        public const double LOW_REST_SECONDS = 0.8;
        /// <summary>First part of the rest between combos during which it is open: Strikes deal damage (s). The rest of the rest guards.</summary>
        public const double GAP_OPENING_SECONDS = 0.6;
        /// <summary>Health fraction under which the rest shortens.</summary>
        public const float LOW_HEALTH_FRACTION = 0.5f;
        /// <summary>Length of the backstep (s).</summary>
        public const double BACKSTEP_SECONDS = 0.25;
        /// <summary>Longest lunge (s).</summary>
        public const double LUNGE_SECONDS = 0.3;
        /// <summary>Backstep distance (u), before the wall limits it.</summary>
        public const float BACKSTEP_DISTANCE = 3f;
        /// <summary>Distance from the player a lunge ends at (u, centre to centre).</summary>
        public const float LUNGE_DISTANCE = 1.5f;

        /// <summary>T to T between the hit before and hit <paramref name="index"/> (≥ 1) of a combo.</summary>
        public static double GapBefore(GatekeeperHit hit, GatekeeperHit previous, int index)
        {
            if (index <= 0) return 0.0;
            if (hit == GatekeeperHit.Darts) return DARTS_LAST_GAP;
            if (previous == GatekeeperHit.Darts) return AFTER_DARTS_GAP;
            switch (hit)
            {
                case GatekeeperHit.Thrust: return THRUST_GAP;
                case GatekeeperHit.Heavy: return HEAVY_GAP;
                default: return SLASH_GAP;
            }
        }

        /// <summary>Rest between combos for the health left (s): 1.2, or 0.8 under half health.</summary>
        public static double RestSeconds(int health, int maxHealth) =>
            maxHealth > 0 && health < maxHealth * LOW_HEALTH_FRACTION ? LOW_REST_SECONDS : REST_SECONDS;

        /// <summary>
        /// Lays a pattern out in time: its Tell 1 is at <paramref name="tell1"/>, the opener's T one lead later. Each hit
        /// carries its <see cref="GatekeeperHit"/> in <see cref="PlannedAttack.Kind"/>. A Darts hit closing the combo gets a
        /// backstep, a melee hit after a Darts opener a lunge, both in the gap before that hit and finished before its
        /// Tell 2.
        /// </summary>
        public static GatekeeperCombo Layout(GatekeeperPattern pattern, double tell1)
        {
            var combo = new GatekeeperCombo();
            GatekeeperHit[] hits = pattern.Hits;
            double opener = tell1 + LEAD_SECONDS;
            double t = opener;
            for (int i = 0; i < hits.Length; i++)
            {
                double previousT = t;
                if (i > 0) t += GapBefore(hits[i], hits[i - 1], i);
                combo.Attacks.Add(new PlannedAttack(t, i, i == hits.Length - 1, i == 0, LEAD_SECONDS + (t - opener), hits.Length,
                    (int)hits[i]));
                if (i == 0) continue;
                if (hits[i] == GatekeeperHit.Darts)
                    combo.Steps.Add(new GatekeeperStep(GatekeeperStepKind.Backstep, previousT + 0.1, BACKSTEP_SECONDS));
                else if (hits[i - 1] == GatekeeperHit.Darts)
                    combo.Steps.Add(new GatekeeperStep(GatekeeperStepKind.Lunge, previousT, LUNGE_SECONDS));
            }
            return combo;
        }
    }

    /// <summary>What the boss must do before its next Tell 1.</summary>
    public enum GatekeeperMove
    {
        /// <summary>It stands where it should: Tell 1 now.</summary>
        Ready = 0,
        /// <summary>Walk toward the player (2 u/s).</summary>
        Walk = 1,
        /// <summary>Back away 3 u.</summary>
        Backstep = 2,
    }

    /// <summary>Where the Gatekeeper stands before a combo (DEV-15 §4) and the x of its scripted steps. Plain math.</summary>
    public static class GatekeeperPositioning
    {
        /// <summary>Walking speed (u/s).</summary>
        public const float WALK_SPEED = 2f;
        /// <summary>A melee opener starts once the player is within this reach in front of it (u; <see cref="Sightless.Combat.AttackReach.CanStart"/>).</summary>
        public const float MELEE_REACH = 1.8f;
        /// <summary>The distance it keeps for a Darts opener (u): it stops walking there.</summary>
        public const float DARTS_KEEP = 5f;
        /// <summary>Closer than this before a Darts opener: it backsteps (u).</summary>
        public const float DARTS_TOO_CLOSE = 3.5f;
        /// <summary>Farther than this before a Darts opener: it walks (u).</summary>
        public const float DARTS_TOO_FAR = 7f;

        /// <summary>
        /// The next move before a Tell 1. <paramref name="canStartMelee"/>: the player is within <see cref="MELEE_REACH"/> in
        /// front of it. <paramref name="distance"/>: centre to centre. <paramref name="wasWalking"/>: it is walking toward a
        /// Darts distance, and goes on until <see cref="DARTS_KEEP"/>.
        /// </summary>
        public static GatekeeperMove Decide(bool opensWithDarts, bool canStartMelee, float distance, bool wasWalking)
        {
            if (!opensWithDarts) return canStartMelee ? GatekeeperMove.Ready : GatekeeperMove.Walk;
            if (distance < DARTS_TOO_CLOSE) return GatekeeperMove.Backstep;
            if (distance > DARTS_TOO_FAR || (wasWalking && distance > DARTS_KEEP)) return GatekeeperMove.Walk;
            return GatekeeperMove.Ready;
        }

        /// <summary>
        /// x after backing away <paramref name="distance"/> from a player on side <paramref name="towardPlayer"/> (1 right, −1
        /// left), never through the walls: its body stays between <paramref name="minX"/> and <paramref name="maxX"/>.
        /// </summary>
        public static float BackstepTarget(float x, int towardPlayer, float distance, float minX, float maxX) =>
            Math.Max(minX, Math.Min(maxX, x - towardPlayer * distance));

        /// <summary>x after closing in to <paramref name="distance"/> from the player (centre to centre), inside the walls.</summary>
        public static float LungeTarget(float x, float playerX, float distance, float minX, float maxX)
        {
            int toward = playerX < x ? -1 : 1;
            float target = playerX - toward * distance;
            // never past where it already is when closer than the lunge distance
            if ((target - x) * toward < 0f) target = x;
            return Math.Max(minX, Math.Min(maxX, target));
        }

        /// <summary>Position at <paramref name="now"/> of a step from <paramref name="from"/> to <paramref name="to"/>.</summary>
        public static float StepAt(GatekeeperStep step, double now, float from, float to)
        {
            if (step.Seconds <= 1e-6) return to;
            double k = Math.Max(0.0, Math.Min(1.0, (now - step.Start) / step.Seconds));
            return from + (to - from) * (float)k;
        }
    }

    /// <summary>
    /// The backstep-evade trigger (GDD 5.7; DEV-15 §4): three Strikes guarded within one second <b>between combos</b> make the
    /// boss back away 3 u and start its next combo at once.
    /// </summary>
    public sealed class GuardedStrikeTracker
    {
        /// <summary>Guarded Strikes that trigger it.</summary>
        public const int COUNT = 3;
        /// <summary>The window they must fall in (s).</summary>
        public const double WINDOW_SECONDS = 1.0;

        private readonly double[] _times = new double[COUNT];
        private int _n;

        /// <summary>
        /// Records a guarded Strike at <paramref name="now"/>. Returns true when it is the third within the window; the
        /// count then starts over.
        /// </summary>
        public bool Record(double now)
        {
            if (_n == COUNT)
            {
                for (int i = 1; i < COUNT; i++) _times[i - 1] = _times[i];
                _n--;
            }
            _times[_n++] = now;
            if (_n < COUNT || now - _times[0] > WINDOW_SECONDS + 1e-9) return false;
            _n = 0;
            return true;
        }

        /// <summary>Forgets what was counted (a combo started, a reset).</summary>
        public void Clear() => _n = 0;
    }
}
