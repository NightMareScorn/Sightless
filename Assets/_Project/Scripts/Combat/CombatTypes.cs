using System;
using UnityEngine;

namespace Sightless.Combat
{
    /// <summary>
    /// The three player responses to an enemy attack (GDD 2.3, DEV-28: only the Parry answers an ordinary attack).
    /// </summary>
    public enum CombatResponse
    {
        /// <summary>Correct against every ordinary attack (Saber, Spear, Darts), facing the attacker.</summary>
        Parry = 0,
        /// <summary>
        /// Correct only against a dangerous attack (the boss, DEV-15). Against an ordinary attack it is not judged: rolling
        /// out of reach makes it miss, still in reach at T it lands.
        /// </summary>
        Dodge = 1,
        /// <summary>The player's own swing (DEV-26 damage); never the answer to an attack.</summary>
        Strike = 2,
    }

    /// <summary>Horizontal side relative to the player. Values are the sign of dx.</summary>
    public enum CombatSide
    {
        /// <summary>To the player's left (dx &lt; 0).</summary>
        Left = -1,
        /// <summary>To the player's right (dx &gt; 0).</summary>
        Right = 1,
    }

    /// <summary>Outcome of one judgement (GDD 2.4 table).</summary>
    public enum CombatResult
    {
        /// <summary>Correct response, correct side, -lateTolerance &lt;= Δ &lt;= Perfect window.</summary>
        Perfect = 0,
        /// <summary>Correct response, correct side, Perfect window &lt; Δ &lt;= window + partial extension.</summary>
        Partial = 1,
        /// <summary>The attack connected: wrong response, wrong side, too early, too late or no answer.</summary>
        Hit = 2,
        /// <summary>
        /// A press that matched no attack ("no attack incoming", or far too early for the next one).
        /// GDD 2.4: no effect at all, no penalty, only the light swing sound.
        /// </summary>
        Whiff = 3,
        /// <summary>
        /// A press made while that response is locked out after an early press (user decision on DEV-05).
        /// Returned by <see cref="CombatResolver.Submit"/> only: never raised through Judged, no sound,
        /// does not extend the lockout and does not count for anti-mash.
        /// </summary>
        Ignored = 4,
        /// <summary>
        /// The player was out of the attack's reach when it landed (T): it missed both ways (GDD 2.3, 5.6; DEV-07
        /// S3b). No damage, no Perfect or Partial even if a press was on time, no Stagger, no Opening and no result
        /// sound (only the attack's own tells were heard).
        /// </summary>
        Miss = 5,
    }

    /// <summary>Where an attack can land (GDD 2.3, 5.6).</summary>
    public enum AttackReachShape
    {
        /// <summary>
        /// A blade or a spear: lands on the side the enemy faces (fixed when the attack is planned), out to the reach
        /// plus both half bodies, |dx| centre to centre. Saber 2 u, Spear 3 u.
        /// </summary>
        Front = 0,
        /// <summary>
        /// Thrown: aimed at where the player stood at Tell 1 (the thrower takes aim and swings, DEV-07 T2) and spread
        /// ± the reach around that point, plus the player's half body. Darts ± 1.5 u.
        /// </summary>
        AroundAimPoint = 1,
    }

    /// <summary>How far a player position is from an attack's reach (debug readout, DEV-07 U2).</summary>
    public readonly struct ReachReport
    {
        /// <summary>Gap to the enemy's body (Front) or to the aim point (thrown), half widths taken off, u (≥ 0).</summary>
        public readonly float Distance;
        /// <summary>The attack's reach (Front) or spread (thrown), u.</summary>
        public readonly float Reach;
        /// <summary>Front attack and the player is behind the enemy (never in reach).</summary>
        public readonly bool Behind;
        /// <summary>The result of the reach test.</summary>
        public readonly bool InReach;

        /// <summary>Creates a report.</summary>
        public ReachReport(float distance, float reach, bool behind, bool inReach)
        {
            Distance = distance;
            Reach = reach;
            Behind = behind;
            InReach = inReach;
        }
    }

    /// <summary>Pure reach tests of GDD 2.3 / 5.6 (DEV-07 S3b). x values are body centres, in units.</summary>
    public static class AttackReach
    {
        private const float EPSILON = 1e-4f;

        /// <summary>
        /// True when the player is on the side the enemy faces (<paramref name="enemyFacing"/>: 1 right, -1 left)
        /// and |dx| ≤ reach + both half widths. A player exactly at the enemy's centre counts as in front.
        /// </summary>
        public static bool InFront(float enemyX, int enemyFacing, float playerX, float reach, float enemyHalfWidth,
            float playerHalfWidth)
        {
            float dx = playerX - enemyX;
            if (dx * (enemyFacing < 0 ? -1f : 1f) < -EPSILON) return false; // behind it
            return Mathf.Abs(dx) <= reach + enemyHalfWidth + playerHalfWidth + EPSILON;
        }

        /// <summary>True when the player is within <paramref name="spread"/> + its half width of the aim point.</summary>
        public static bool NearAimPoint(float aimX, float playerX, float spread, float playerHalfWidth) =>
            Mathf.Abs(playerX - aimX) <= spread + playerHalfWidth + EPSILON;

        /// <summary>
        /// When a thrown attack takes its aim (GDD 2.3, DEV-07 T2): at Tell 1, i.e. <paramref name="leadFromTell1"/>
        /// before T, not at Tell 2. A roll after hearing Tell 1 can leave the spread.
        /// </summary>
        public static double AimTime(double activeTime, double leadFromTell1) => activeTime - leadFromTell1;

        /// <summary>
        /// When throw <paramref name="hitIndex"/> of a combo takes its aim (DEV-28, user decision Q3): the first at Tell 1
        /// (<paramref name="leadFromTell1"/> before its T), each later one when the throw before it lands (one
        /// <paramref name="hitGap"/> before its own T): the thrower aims again as it throws.
        /// </summary>
        public static double AimTime(double activeTime, double leadFromTell1, int hitIndex, double hitGap) =>
            hitIndex <= 0 ? activeTime - leadFromTell1 : activeTime - hitGap;

        /// <summary>
        /// True when an enemy may start (plan) an attack on the player now (DEV-25 D, E); otherwise it asks for no turn.
        /// <list type="bullet">
        /// <item><see cref="AttackReachShape.Front"/> (Saber, Spear): the player is in the reach the attack is judged with,
        /// the enemy facing the player (as <c>PlanAttack</c> fixes it): <see cref="InFront"/> with
        /// <paramref name="reach"/> and both half bodies. <paramref name="maxRange"/> is not used.</item>
        /// <item><see cref="AttackReachShape.AroundAimPoint"/> (Darts): the straight-line distance, body centre to body
        /// centre, vertical included, is at most <paramref name="maxRange"/> (0 = no limit). Darts 10 u, also onto another
        /// floor (a ledge, a roof).</item>
        /// </list>
        /// </summary>
        /// <example><code>
        /// bool start = AttackReach.CanStart(AttackReachShape.Front, 2f, 0f, new Vector2(0f, 0.9f), new Vector2(2.5f, 0.9f), 0.4f, 0.3f); // true
        /// </code></example>
        public static bool CanStart(AttackReachShape shape, float reach, float maxRange, Vector2 enemyCentre,
            Vector2 playerCentre, float enemyHalfWidth, float playerHalfWidth)
        {
            if (shape == AttackReachShape.AroundAimPoint)
                return maxRange <= 0f || Vector2.Distance(enemyCentre, playerCentre) <= maxRange + EPSILON;
            int towardPlayer = playerCentre.x < enemyCentre.x ? -1 : 1;
            return InFront(enemyCentre.x, towardPlayer, playerCentre.x, reach, enemyHalfWidth, playerHalfWidth);
        }

        /// <summary>
        /// The numbers behind <see cref="IsInReach"/> for the debug readout (DEV-07 U2). Front: the gap between the two
        /// bodies (|dx| − both half widths, 0 when they touch) and whether the player is behind the enemy; thrown: the
        /// distance from the aim point less the player's half width. In reach ⇔ not behind and distance ≤ reach.
        /// </summary>
        public static ReachReport Report(AttackReachShape shape, float reach, float enemyX, int enemyFacing,
            float enemyHalfWidth, float aimX, float playerX, float playerHalfWidth)
        {
            bool aim = shape == AttackReachShape.AroundAimPoint;
            float distance = aim
                ? Mathf.Abs(playerX - aimX) - playerHalfWidth
                : Mathf.Abs(playerX - enemyX) - enemyHalfWidth - playerHalfWidth;
            float dx = playerX - enemyX;
            bool behind = !aim && dx * (enemyFacing < 0 ? -1f : 1f) < -EPSILON;
            bool inReach = IsInReach(shape, reach, enemyX, enemyFacing, enemyHalfWidth, aimX, playerX, playerHalfWidth);
            return new ReachReport(Mathf.Max(0f, distance), reach, behind, inReach);
        }

        /// <summary>
        /// Debug line for a Dodge judged with the roll position predicted at T (DEV-07 U2), e.g.
        /// "Dodge vs Spearman: predicted 3.4 u at T (reach 3.0) → MISS".
        /// </summary>
        public static string DodgeLine(string enemy, ReachReport r, CombatResult result)
        {
            string verdict = result.ToString().ToUpperInvariant();
            string where = r.Behind ? $"behind it, {r.Distance:0.0} u" : $"{r.Distance:0.0} u";
            return $"Dodge vs {enemy}: predicted {where} at T (reach {r.Reach:0.0}) → {verdict}";
        }

        /// <summary>One test for either shape (<paramref name="aimX"/> is used only by <see cref="AttackReachShape.AroundAimPoint"/>).</summary>
        public static bool IsInReach(AttackReachShape shape, float reach, float enemyX, int enemyFacing,
            float enemyHalfWidth, float aimX, float playerX, float playerHalfWidth) =>
            shape == AttackReachShape.AroundAimPoint
                ? NearAimPoint(aimX, playerX, reach, playerHalfWidth)
                : InFront(enemyX, enemyFacing, playerX, reach, enemyHalfWidth, playerHalfWidth);
    }

    /// <summary>Why an attack resolved as <see cref="CombatResult.Hit"/>.</summary>
    public enum HitReason
    {
        /// <summary>Not a hit.</summary>
        None = 0,
        /// <summary>No press came for the attack at all.</summary>
        Unanswered = 1,
        /// <summary>The attack went unanswered after an early press (before the Partial window opened) and no later press answered it.</summary>
        TooEarly = 2,
        /// <summary>A press came after Δ fell below -lateTolerance.</summary>
        TooLate = 3,
        /// <summary>A press inside the window used the wrong response (e.g. Dodge against Saber).</summary>
        WrongResponse = 4,
        /// <summary>The correct response inside the window, but facing away from the attacker.</summary>
        WrongSide = 5,
    }

    /// <summary>Helpers for <see cref="CombatSide"/>.</summary>
    public static class CombatSides
    {
        /// <summary>Side of a point at horizontal offset <paramref name="dx"/> from the player. dx = 0 maps to <paramref name="whenZero"/>.</summary>
        public static CombatSide FromOffset(float dx, CombatSide whenZero = CombatSide.Right)
        {
            if (dx < 0f) return CombatSide.Left;
            if (dx > 0f) return CombatSide.Right;
            return whenZero;
        }

        /// <summary>Side from a facing direction sign (negative = left, otherwise right).</summary>
        public static CombatSide FromSign(int sign) => sign < 0 ? CombatSide.Left : CombatSide.Right;

        /// <summary>Single-letter label used by logs and telemetry ("L" / "R").</summary>
        public static string ToLetter(this CombatSide side) => side == CombatSide.Left ? "L" : "R";
    }

    /// <summary>
    /// What the resolver needs to know about an attack type. Built from an
    /// <see cref="AttackDefinition"/> asset (<see cref="AttackDefinition.ToSpec"/>) or directly in tests.
    /// </summary>
    public readonly struct AttackSpec
    {
        /// <summary>Display / telemetry name of the attack, e.g. "Saber".</summary>
        public readonly string Name;
        /// <summary>The only response that blocks this attack (GDD 2.3).</summary>
        public readonly CombatResponse CorrectResponse;
        /// <summary>Damage dealt to the player when the attack connects (GDD 2.6: normal attack 20).</summary>
        public readonly int Damage;
        /// <summary>
        /// True when the response must face the attacker (GDD 2.3). DEV-28: true for every ordinary attack, all answered
        /// by a Parry facing the attacker.
        /// </summary>
        public readonly bool RequiresFacing;

        /// <summary>Creates a spec.</summary>
        public AttackSpec(string name, CombatResponse correctResponse, int damage, bool requiresFacing = true)
        {
            Name = name ?? string.Empty;
            CorrectResponse = correctResponse;
            Damage = damage;
            RequiresFacing = requiresFacing;
        }

        /// <summary>True when <paramref name="response"/> facing <paramref name="facing"/> answers an attack from <paramref name="side"/>.</summary>
        public bool IsAnsweredBy(CombatResponse response, CombatSide facing, CombatSide side) =>
            response == CorrectResponse && (!RequiresFacing || facing == side);
    }

    /// <summary>
    /// One registered enemy attack waiting for a judgement. Created by
    /// <see cref="CombatResolver.RegisterAttack"/>; the handle stays valid after resolution.
    /// </summary>
    public sealed class IncomingAttack
    {
        internal IncomingAttack(int id, AttackSpec spec, CombatSide side, double activeTime, double leadTime, object source,
            Func<bool> inReach, int comboHits = 1, int hitIndex = 0)
        {
            ComboHits = Math.Max(1, comboHits);
            HitIndex = Math.Max(0, hitIndex);
            InReach = inReach;
            Id = id;
            Spec = spec;
            Side = side;
            ActiveTime = activeTime;
            LeadTime = leadTime;
            Source = source;
        }

        /// <summary>Unique id within one resolver.</summary>
        public int Id { get; }
        /// <summary>Attack type data.</summary>
        public AttackSpec Spec { get; }
        /// <summary>Side the attack comes from, fixed at registration.</summary>
        public CombatSide Side { get; }
        /// <summary>T = 0: start of the Active phase, on the game clock (dsp seconds).</summary>
        public double ActiveTime { get; }
        /// <summary>Lead time used for Tell 1 (telemetry only).</summary>
        public double LeadTime { get; }
        /// <summary>Whoever registered the attack (the enemy). Used to route results back.</summary>
        public object Source { get; }
        /// <summary>Number of hits of the combo this attack belongs to (DEV-28; 1 for a single attack).</summary>
        public int ComboHits { get; }
        /// <summary>Position of this attack in its combo, 0 = the opener (DEV-28).</summary>
        public int HitIndex { get; }
        /// <summary>True for the last hit of its combo (a single attack is its own last hit).</summary>
        public bool IsLastHit => HitIndex >= ComboHits - 1;
        /// <summary>True once the attack has a judgement or was cancelled.</summary>
        public bool IsResolved { get; internal set; }
        /// <summary>True if it was cancelled (e.g. the enemy was staggered) rather than judged.</summary>
        public bool IsCancelled { get; internal set; }
        /// <summary>
        /// Is the player within reach now? Asked once: at the press that answers the attack, or when it lands (T) if
        /// unanswered. Null = always (no reach rule). Out of reach turns the attack into a
        /// <see cref="CombatResult.Miss"/> (DEV-07 S3b, T7).
        /// </summary>
        public Func<bool> InReach { get; }
        /// <summary>True once the reach was checked (at the press or at T).</summary>
        public bool ReachChecked { get; internal set; }
        /// <summary>Δ of the most recent press that was too early for this attack, or NaN.</summary>
        public double LastEarlyDelta { get; internal set; } = double.NaN;
    }

    /// <summary>
    /// Immutable record of one judgement. Raised by <see cref="CombatResolver.Judged"/>; carries
    /// every column of the telemetry row in the tech doc §4 that combat owns (attack, side, action,
    /// action_side, delta_ms, result, lead_s), so TelemetryLogger can subscribe later without changes here.
    /// </summary>
    public readonly struct JudgementRecord
    {
        /// <summary>Outcome.</summary>
        public readonly CombatResult Result;
        /// <summary>Why it was a hit; <see cref="HitReason.None"/> otherwise.</summary>
        public readonly HitReason Reason;
        /// <summary>The attack judged, or null for a <see cref="CombatResult.Whiff"/> with no attack pending.</summary>
        public readonly IncomingAttack Attack;
        /// <summary>The response pressed, or null when the attack resolved without a press.</summary>
        public readonly CombatResponse? Response;
        /// <summary>The side the player faced when pressing, or null without a press.</summary>
        public readonly CombatSide? PressSide;
        /// <summary>Δ = t_active - (t_input - t_audio_offset) in seconds (positive = early). NaN when undefined.</summary>
        public readonly double Delta;
        /// <summary>Raw press time on the game clock, or NaN.</summary>
        public readonly double PressTime;
        /// <summary>Game-clock time at which the judgement was made.</summary>
        public readonly double ResolvedAt;
        /// <summary>True when the anti-mash rule halved the Perfect window for this press.</summary>
        public readonly bool Mashed;

        /// <summary>Creates a record.</summary>
        public JudgementRecord(CombatResult result, HitReason reason, IncomingAttack attack,
            CombatResponse? response, CombatSide? pressSide, double delta, double pressTime,
            double resolvedAt, bool mashed)
        {
            Result = result;
            Reason = reason;
            Attack = attack;
            Response = response;
            PressSide = pressSide;
            Delta = delta;
            PressTime = pressTime;
            ResolvedAt = resolvedAt;
            Mashed = mashed;
        }

        /// <summary>True when <see cref="Delta"/> is defined.</summary>
        public bool HasDelta => !double.IsNaN(Delta);

        /// <summary>Δ in whole milliseconds (0 when undefined).</summary>
        public int DeltaMs => HasDelta ? (int)Math.Round(Delta * 1000.0) : 0;

        /// <summary>Source object of the judged attack, or null.</summary>
        public object Source => Attack?.Source;

        /// <inheritdoc />
        public override string ToString()
        {
            if (Result == CombatResult.Miss)
                return $"MISS  {(Attack == null ? "no attack" : $"{Attack.Spec.Name} from {Attack.Side}")}  out of reach (miss)";
            string attack = Attack == null ? "no attack" : $"{Attack.Spec.Name} from {Attack.Side}";
            string press = Response.HasValue ? $"{Response.Value} facing {PressSide}" : "no press";
            string delta = HasDelta ? $"Δ {(DeltaMs >= 0 ? "+" : "")}{DeltaMs} ms" : "Δ n/a";
            string reason = Reason == HitReason.None ? string.Empty : $" ({Reason})";
            string mash = Mashed ? " [mashed: Perfect window halved]" : string.Empty;
            return $"{Result.ToString().ToUpperInvariant()}{reason}  {attack}  {delta}  [{press}]{mash}";
        }
    }
}
