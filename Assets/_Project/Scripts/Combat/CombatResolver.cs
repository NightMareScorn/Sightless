using System;
using System.Collections.Generic;
using Sightless.Core.Timing;

namespace Sightless.Combat
{
    /// <summary>
    /// Judges player responses against registered enemy attacks (GDD 2.3, 2.4; tech doc §2.1, §2.2
    /// "Combat Resolver"). Plain C#: the clock is injected and every time is a double on the shared
    /// dsp timeline, so the class is unit-tested with a fake clock.
    ///
    /// Rules implemented:
    /// <list type="bullet">
    /// <item>Δ = t_active - (t_input - t_audio_offset); positive = early.</item>
    /// <item>A press is matched against pending attacks whose Δ lies in [-late, window + partial].
    /// Among those, an attack the press answers correctly (right response AND right side, unless the
    /// attack does not require facing, e.g. the Spear) wins;
    /// ties go to the earliest Active time. Correct → Perfect or Partial by Δ.</item>
    /// <item>If attacks are in range but none is answered correctly, the earliest one resolves as
    /// Hit (WrongResponse or WrongSide).</item>
    /// <item>If no attack is in range the press is a Whiff: no effect, no penalty (GDD 2.4
    /// "no attack incoming").</item>
    /// <item>Early press (user decision on DEV-05): a press too early for a pending attack whose Tell 1
    /// has already sounded is a Whiff that locks THAT response out for EarlyPressLockoutSeconds
    /// (default 0.12 s). Presses of that response during the lockout return
    /// <see cref="CombatResult.Ignored"/> (no event, no new lockout, no anti-mash). A press at or after
    /// the lockout end is judged normally against the same attack, so an early press is not a
    /// guaranteed Hit. If the lockout outlasts the window, the attack lands as Hit (TooEarly).</item>
    /// <item>A press arriving after Δ &lt; -late for a pending attack resolves that attack as Hit (TooLate).</item>
    /// <item><see cref="Tick"/> resolves attacks nobody answered as Hit once
    /// (now - offset) &gt; t_active + late + grace.</item>
    /// <item>Reach (GDD 2.3, 5.6; DEV-07 S3b): an attack registered with a reach test is checked once, when it
    /// lands (first Tick at or after T). Out of reach → <see cref="CombatResult.Miss"/> for both sides, whatever was
    /// pressed. A press that answers such an attack before T is raised through <see cref="Answered"/> at once and
    /// its result (Perfect, Partial or a wrong-press Hit) waits for T; at T it is raised through Judged, or replaced
    /// by the Miss.</item>
    /// <item>Anti-mash (GDD 2.4): a Parry pressed less than MashInterval after the previous Parry
    /// gets its Perfect window scaled by MashPerfectScale. The first press after an early-press
    /// lockout ends is exempt; presses without a lockout keep the rule.</item>
    /// </list>
    /// </summary>
    public sealed class CombatResolver
    {
        private readonly IGameClock _clock;
        private readonly List<IncomingAttack> _pending = new List<IncomingAttack>();
        private readonly List<IncomingAttack> _scratch = new List<IncomingAttack>();
        private readonly List<IncomingAttack> _awaiting = new List<IncomingAttack>();
        private int _nextId = 1;
        private double _lastParryPress = double.NegativeInfinity;
        private readonly double[] _lockoutUntil = NewLockouts();
        private readonly bool[] _awaitingFirstAfterLockout = new bool[NewLockouts().Length];

        /// <summary>Creates a resolver.</summary>
        /// <param name="clock">Shared game clock (dsp seconds).</param>
        /// <param name="windows">Timing windows (GDD 2.4).</param>
        /// <param name="unansweredGraceSeconds">
        /// Extra time after the late tolerance before an unanswered attack is declared a Hit, so a
        /// press whose event is delivered a frame after its timestamp is still judged.
        /// </param>
        /// <param name="earlyPressLockoutSeconds">Lockout of a response after an early press (s).</param>
        public CombatResolver(IGameClock clock, JudgementWindows windows, double unansweredGraceSeconds = 0.05,
            double earlyPressLockoutSeconds = 0.12)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            Windows = windows;
            UnansweredGraceSeconds = unansweredGraceSeconds;
            EarlyPressLockoutSeconds = earlyPressLockoutSeconds;
        }

        /// <summary>
        /// How long a response is locked out after an early press (Tell 1 heard, window not open yet).
        /// Measured on raw press times; a press at exactly the lockout end is judged.
        /// </summary>
        public double EarlyPressLockoutSeconds { get; set; }

        /// <summary>Raw press time until which <paramref name="response"/> is ignored (negative infinity when not locked).</summary>
        public double LockedUntil(CombatResponse response) => _lockoutUntil[(int)response];

        /// <summary>Raised for every judgement: Perfect, Partial, Hit, Whiff and Miss.</summary>
        public event Action<JudgementRecord> Judged;

        /// <summary>
        /// A press answered an attack (Perfect, Partial, or a Hit by a wrong press), raised at the press and before
        /// <see cref="Judged"/>. For an attack with a reach test that has not landed yet this is provisional: the
        /// final result comes through Judged at T, and may be a Miss. Used for what must happen at the press (the
        /// roll pulled behind the Spearman).
        /// </summary>
        public event Action<JudgementRecord> Answered;

        /// <summary>
        /// Sandbox debug (DEV-07 S1, key F2): the next press that answers an attack correctly (right response and side)
        /// is judged Partial whatever its timing, then this turns itself off. Wrong presses, Hits and Whiffs are not
        /// changed and leave it armed. Real Partials are only 30 ms wide, too narrow to hit by hand for testing.
        /// </summary>
        public bool ForceNextPartial { get; set; }

        /// <summary>Current timing windows. May be swapped at any time (area change, DDA).</summary>
        public JudgementWindows Windows { get; set; }

        /// <summary>
        /// Measured headphone latency t_audio_offset (s), subtracted from press times (GDD 3.4).
        /// Set by AudioCalibration later; 0 until then.
        /// </summary>
        public double AudioOffsetSeconds { get; set; }

        /// <summary>See constructor.</summary>
        public double UnansweredGraceSeconds { get; set; }

        /// <summary>Attacks registered and not yet resolved, in registration order.</summary>
        public IReadOnlyList<IncomingAttack> PendingAttacks => _pending;

        /// <summary>The injected clock.</summary>
        public IGameClock Clock => _clock;

        /// <summary>Registers an attack whose Active phase starts at <paramref name="activeTime"/>.</summary>
        /// <param name="spec">Attack type data.</param>
        /// <param name="side">Side relative to the player, fixed for this attack.</param>
        /// <param name="activeTime">T = 0 on the game clock.</param>
        /// <param name="leadTime">Lead time of Tell 1 (telemetry only).</param>
        /// <param name="source">The enemy; results for this attack carry it back.</param>
        /// <param name="inReach">Asked once at T: is the player within reach? Null = always (no Miss).</param>
        public IncomingAttack RegisterAttack(AttackSpec spec, CombatSide side, double activeTime,
            double leadTime = 0.0, object source = null, Func<bool> inReach = null)
        {
            var attack = new IncomingAttack(_nextId++, spec, side, activeTime, leadTime, source, inReach);
            _pending.Add(attack);
            return attack;
        }

        /// <summary>
        /// Removes a pending attack without a judgement (enemy staggered, killed or despawned).
        /// Returns false if it was already resolved.
        /// </summary>
        public bool CancelAttack(IncomingAttack attack)
        {
            if (attack == null || attack.IsResolved) return false;
            attack.IsResolved = true;
            attack.IsCancelled = true;
            _pending.Remove(attack);
            _awaiting.Remove(attack);
            attack.IsAwaitingReach = false;
            return true;
        }

        /// <summary>Cancels every pending attack whose source is <paramref name="source"/>. Returns how many.</summary>
        public int CancelAttacksFrom(object source)
        {
            int count = 0;
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                IncomingAttack a = _pending[i];
                if (!ReferenceEquals(a.Source, source)) continue;
                a.IsResolved = true;
                a.IsCancelled = true;
                _pending.RemoveAt(i);
                count++;
            }
            for (int i = _awaiting.Count - 1; i >= 0; i--)
            {
                IncomingAttack a = _awaiting[i];
                if (!ReferenceEquals(a.Source, source)) continue;
                a.IsResolved = true;
                a.IsCancelled = true;
                a.IsAwaitingReach = false;
                _awaiting.RemoveAt(i);
                count++;
            }
            return count;
        }

        /// <summary>
        /// Judges one press. <paramref name="pressTime"/> is the input timestamp on the game clock
        /// (InputReader already converts to the dsp timeline; the audio offset is applied here).
        /// Returns the record for this press (may also raise extra TooLate Hits for overdue attacks).
        /// </summary>
        public JudgementRecord Submit(CombatResponse response, CombatSide facing, double pressTime)
        {
            JudgementWindows w = Windows;
            double now = _clock.Now;

            // Locked out after an early press: ignored entirely (no event, no extension, no mash history).
            if (pressTime < _lockoutUntil[(int)response] - TimingJudge.BOUNDARY_EPSILON)
                return new JudgementRecord(CombatResult.Ignored, HitReason.None, null, response, facing,
                    double.NaN, pressTime, now, false);

            // The first press after an early-press lockout ends is exempt from anti-mash (user decision
            // 10/11): the lockout already punished the early press.
            bool firstAfterLockout = _awaitingFirstAfterLockout[(int)response];
            _awaitingFirstAfterLockout[(int)response] = false;

            bool mashed = false;
            if (response == CombatResponse.Parry)
            {
                mashed = !firstAfterLockout
                    && pressTime - _lastParryPress < w.MashInterval - TimingJudge.BOUNDARY_EPSILON;
                _lastParryPress = pressTime;
            }

            // 1. Attacks this press is too late for have connected.
            _scratch.Clear();
            foreach (IncomingAttack a in _pending)
                if (TimingJudge.Classify(Delta(a, pressTime), w) == TimingBand.TooLate) _scratch.Add(a);
            foreach (IncomingAttack a in _scratch)
            {
                if (a.IsResolved) continue; // a handler may have cancelled it
                Settle(a, new JudgementRecord(CombatResult.Hit, HitReason.TooLate, a, response, facing,
                    Delta(a, pressTime), pressTime, now, mashed));
            }

            // 2. Pick the attack this press answers.
            IncomingAttack best = null;      // correct response and side
            IncomingAttack earliest = null;  // any attack in range
            IncomingAttack nextEarly = null; // in the future, beyond the Partial band
            for (int i = 0; i < _pending.Count; i++)
            {
                IncomingAttack a = _pending[i];
                double d = Delta(a, pressTime);
                if (TimingJudge.Classify(d, w) == TimingBand.TooEarly)
                {
                    if (nextEarly == null || a.ActiveTime < nextEarly.ActiveTime) nextEarly = a;
                    continue;
                }

                if (earliest == null || a.ActiveTime < earliest.ActiveTime) earliest = a;
                bool correct = a.Spec.IsAnsweredBy(response, facing, a.Side);
                if (correct && (best == null || a.ActiveTime < best.ActiveTime)) best = a;
            }

            JudgementRecord record;
            if (best != null)
            {
                double d = Delta(best, pressTime);
                CombatResult result = TimingJudge.Classify(d, w, mashed) == TimingBand.Perfect
                    ? CombatResult.Perfect
                    : CombatResult.Partial;
                if (ForceNextPartial)
                {
                    result = CombatResult.Partial;
                    ForceNextPartial = false;
                }
                record = new JudgementRecord(result, HitReason.None, best, response, facing, d, pressTime, now, mashed);
                record = Settle(best, record);
            }
            else if (earliest != null)
            {
                double d = Delta(earliest, pressTime);
                HitReason reason = earliest.Spec.CorrectResponse != response ? HitReason.WrongResponse : HitReason.WrongSide;
                record = new JudgementRecord(CombatResult.Hit, reason, earliest, response, facing, d, pressTime, now, mashed);
                record = Settle(earliest, record);
            }
            else
            {
                // No attack in range: no effect. An early press after Tell 1 locks this response out briefly.
                double d = double.NaN;
                if (nextEarly != null)
                {
                    d = Delta(nextEarly, pressTime);
                    nextEarly.LastEarlyDelta = d;
                    if (Tell1Heard(nextEarly, pressTime))
                    {
                        _lockoutUntil[(int)response] = pressTime + EarlyPressLockoutSeconds;
                        _awaitingFirstAfterLockout[(int)response] = true;
                    }
                }
                record = new JudgementRecord(CombatResult.Whiff, HitReason.None, nextEarly, response, facing,
                    d, pressTime, now, mashed);
                Judged?.Invoke(record);
            }

            return record;
        }

        /// <summary>
        /// Resolves attacks that went unanswered. Call once per frame, after input has been delivered.
        /// An attack expires when (now - offset) &gt; t_active + LateTolerance + grace.
        /// </summary>
        public void Tick()
        {
            CheckReachAtActiveTime(_clock.Now);
            if (_pending.Count == 0) return;
            double now = _clock.Now;
            double perceivedNow = now - AudioOffsetSeconds;
            double limit = Windows.LateTolerance + UnansweredGraceSeconds + TimingJudge.BOUNDARY_EPSILON;

            _scratch.Clear();
            foreach (IncomingAttack a in _pending)
                if (perceivedNow - a.ActiveTime > limit) _scratch.Add(a);
            foreach (IncomingAttack a in _scratch)
            {
                if (a.IsResolved) continue; // a handler may have cancelled it
                bool early = !double.IsNaN(a.LastEarlyDelta);
                Resolve(a, new JudgementRecord(CombatResult.Hit,
                    early ? HitReason.TooEarly : HitReason.Unanswered, a, null, null,
                    a.LastEarlyDelta, double.NaN, now, false));
            }
        }

        /// <summary>Forgets all pending attacks and the anti-mash history (room reset, respawn).</summary>
        public void Clear()
        {
            foreach (IncomingAttack a in _pending)
            {
                a.IsResolved = true;
                a.IsCancelled = true;
            }
            _pending.Clear();
            foreach (IncomingAttack a in _awaiting)
            {
                a.IsResolved = true;
                a.IsCancelled = true;
                a.IsAwaitingReach = false;
            }
            _awaiting.Clear();
            _lastParryPress = double.NegativeInfinity;
            for (int i = 0; i < _lockoutUntil.Length; i++) _lockoutUntil[i] = double.NegativeInfinity;
            for (int i = 0; i < _awaitingFirstAfterLockout.Length; i++) _awaitingFirstAfterLockout[i] = false;
        }

        /// <summary>
        /// True when the attack's Tell 1 (T - lead) has sounded by the perceived press time.
        /// An attack registered without a lead time (0) counts as heard.
        /// </summary>
        private bool Tell1Heard(IncomingAttack a, double pressTime) =>
            a.LeadTime <= 0.0 ||
            pressTime - AudioOffsetSeconds >= a.ActiveTime - a.LeadTime - TimingJudge.BOUNDARY_EPSILON;

        private static double[] NewLockouts()
        {
            var values = new double[Enum.GetValues(typeof(CombatResponse)).Length];
            for (int i = 0; i < values.Length; i++) values[i] = double.NegativeInfinity;
            return values;
        }

        private double Delta(IncomingAttack a, double pressTime) =>
            TimingJudge.ComputeDelta(a.ActiveTime, pressTime, AudioOffsetSeconds);

        private void Resolve(IncomingAttack attack, in JudgementRecord record)
        {
            attack.IsResolved = true;
            attack.IsAwaitingReach = false;
            _pending.Remove(attack);
            _awaiting.Remove(attack);
            Judged?.Invoke(record);
        }

        /// <summary>
        /// A press (or a late press) decided <paramref name="record"/> for <paramref name="attack"/>. Without a reach
        /// test, or once the reach was checked in reach, it is final. If T has passed but the reach is not checked
        /// yet (press delivered in the frame of T), the reach is checked now. Before T the result is held until T.
        /// Returns the record as it stands now (the Miss when out of reach).
        /// </summary>
        private JudgementRecord Settle(IncomingAttack attack, JudgementRecord record)
        {
            if (attack.InReach == null || attack.ReachChecked)
            {
                Answered?.Invoke(record);
                if (!attack.IsResolved) Resolve(attack, record);
                return record;
            }

            double now = _clock.Now;
            if (now >= attack.ActiveTime - TimingJudge.BOUNDARY_EPSILON)
            {
                attack.ReachChecked = true;
                if (!attack.InReach()) return ResolveMiss(attack, record.Response, record.PressSide, now);
                Answered?.Invoke(record);
                if (!attack.IsResolved) Resolve(attack, record);
                return record;
            }

            attack.Provisional = record;
            attack.IsAwaitingReach = true;
            _pending.Remove(attack);
            _awaiting.Add(attack);
            Answered?.Invoke(record);
            return record;
        }

        /// <summary>Checks the reach of every attack that has landed and not been checked yet (see class remarks).</summary>
        private void CheckReachAtActiveTime(double now)
        {
            _scratch.Clear();
            foreach (IncomingAttack a in _pending)
                if (a.InReach != null && !a.ReachChecked && now >= a.ActiveTime - TimingJudge.BOUNDARY_EPSILON) _scratch.Add(a);
            foreach (IncomingAttack a in _awaiting)
                if (!a.ReachChecked && now >= a.ActiveTime - TimingJudge.BOUNDARY_EPSILON) _scratch.Add(a);
            _scratch.Sort((x, y) => x.ActiveTime.CompareTo(y.ActiveTime));

            foreach (IncomingAttack a in _scratch)
            {
                if (a.IsResolved) continue; // a handler may have cancelled it
                a.ReachChecked = true;
                bool inReach = a.InReach();
                if (a.IsAwaitingReach)
                {
                    JudgementRecord held = a.Provisional;
                    if (inReach)
                        Resolve(a, new JudgementRecord(held.Result, held.Reason, a, held.Response, held.PressSide,
                            held.Delta, held.PressTime, now, held.Mashed));
                    else
                        ResolveMiss(a, held.Response, held.PressSide, now);
                }
                else if (!inReach)
                {
                    ResolveMiss(a, null, null, now);
                }
                // In reach and unanswered: stays pending for a late press or the Unanswered Hit.
            }
        }

        private JudgementRecord ResolveMiss(IncomingAttack attack, CombatResponse? response, CombatSide? side, double now)
        {
            var miss = new JudgementRecord(CombatResult.Miss, HitReason.None, attack, response, side, double.NaN,
                double.NaN, now, false);
            Resolve(attack, miss);
            return miss;
        }
    }
}
