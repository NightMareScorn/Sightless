using System;
using System.Collections.Generic;

namespace Sightless.Enemies
{
    /// <summary>One attack of a combo, ready to be scheduled.</summary>
    public readonly struct PlannedAttack
    {
        /// <summary>T: start of the Active phase on the game clock.</summary>
        public readonly double ActiveTime;
        /// <summary>Position in the combo, 0 = the opener.</summary>
        public readonly int Index;
        /// <summary>True for the last hit (a single attack is its own last hit).</summary>
        public readonly bool IsLastHit;
        /// <summary>
        /// True for the opener only: the combo has one Tell 1 (user decision Q11); every hit has its own Tell 2.
        /// </summary>
        public readonly bool PlaysTell1;
        /// <summary>Seconds from the combo's Tell 1 to this hit's T (the lead the resolver uses for early presses).</summary>
        public readonly double LeadFromTell1;
        /// <summary>Number of hits of the combo this hit belongs to (DEV-28: Tell 1 tells it).</summary>
        public readonly int ComboHits;
        /// <summary>
        /// What kind of hit this is for an enemy that mixes attacks in one combo (DEV-15: the Gatekeeper's
        /// <see cref="GatekeeperHit"/>); 0 for everyone else.
        /// </summary>
        public readonly int Kind;

        /// <summary>Creates a planned attack.</summary>
        public PlannedAttack(double activeTime, int index, bool isLastHit, bool playsTell1, double leadFromTell1,
            int comboHits = 1, int kind = 0)
        {
            Kind = kind;
            ActiveTime = activeTime;
            Index = index;
            IsLastHit = isLastHit;
            PlaysTell1 = playsTell1;
            LeadFromTell1 = leadFromTell1;
            ComboHits = Math.Max(1, comboHits);
        }
    }

    /// <summary>
    /// When a standing enemy attacks (GDD 5.6), as plain C#: combos of one or more hits repeated on a fixed
    /// interval. DEV-28: the number of hits of each combo comes from a <see cref="HitCountPicker"/>, drawn when the combo
    /// becomes the next one (<see cref="NextComboHits"/>), so skipping and turns use the span of the combo actually coming. A whole combo is planned at once, <see cref="ScheduleAheadSeconds"/> before its Tell 1, so the
    /// tells can be handed to PlayScheduled. A combo whose Tell 1 is already in the past (hitch, pause, a
    /// Stagger) is skipped whole: a hit is never played without the Tell 1 that announces it.
    /// </summary>
    public sealed class ComboPlanner
    {
        private const double EPSILON = 1e-9;

        private readonly double[] _gaps;      // fixed gaps (the fixed-count constructor), or null
        private readonly HitCountPicker _picker;
        private readonly double _hitGap;
        private double _nextOpener = double.NaN;
        private int _nextHits;

        /// <summary>Creates a planner whose combos always have the same hits.</summary>
        /// <param name="gapsSeconds">Gaps between consecutive hits of a combo (empty = single attack).</param>
        /// <param name="comboIntervalSeconds">Last hit of a combo to the opener of the next (s).</param>
        /// <param name="leadSeconds">Tell 1 to the opener's T (s).</param>
        /// <param name="scheduleAheadSeconds">How far ahead of Tell 1 a combo is planned (s).</param>
        public ComboPlanner(IReadOnlyList<double> gapsSeconds, double comboIntervalSeconds, double leadSeconds,
            double scheduleAheadSeconds)
        {
            _gaps = new double[gapsSeconds?.Count ?? 0];
            for (int i = 0; i < _gaps.Length; i++) _gaps[i] = gapsSeconds[i];
            _picker = HitCountPicker.Fixed(_gaps.Length + 1);
            _nextHits = _gaps.Length + 1;
            ComboIntervalSeconds = comboIntervalSeconds;
            LeadSeconds = leadSeconds;
            ScheduleAheadSeconds = scheduleAheadSeconds;
        }

        /// <summary>Creates a planner whose combos draw their hits from <paramref name="picker"/> (DEV-28).</summary>
        /// <param name="picker">Hits per combo.</param>
        /// <param name="hitGapSeconds">T to T between the hits of one combo (s).</param>
        /// <param name="comboIntervalSeconds">Last hit of a combo to the opener of the next (s).</param>
        /// <param name="leadSeconds">Tell 1 to the opener's T (s).</param>
        /// <param name="scheduleAheadSeconds">How far ahead of Tell 1 a combo is planned (s).</param>
        public ComboPlanner(HitCountPicker picker, double hitGapSeconds, double comboIntervalSeconds, double leadSeconds,
            double scheduleAheadSeconds)
        {
            _picker = picker ?? throw new ArgumentNullException(nameof(picker));
            _hitGap = hitGapSeconds;
            _nextHits = _picker.Next();
            ComboIntervalSeconds = comboIntervalSeconds;
            LeadSeconds = leadSeconds;
            ScheduleAheadSeconds = scheduleAheadSeconds;
        }

        /// <summary>Hits of the next combo (drawn when it became the next one).</summary>
        public int NextComboHits => _nextHits;

        /// <summary>Hits of the next combo (kept for the fixed-count callers).</summary>
        public int HitsPerCombo => _nextHits;

        /// <summary>T to T between hit <paramref name="index"/> − 1 and hit <paramref name="index"/> (index ≥ 1).</summary>
        private double GapBefore(int index) => _gaps != null ? _gaps[index - 1] : _hitGap;

        private void DrawNext() => _nextHits = _picker.Next();
        /// <summary>See constructor.</summary>
        public double ComboIntervalSeconds { get; set; }
        /// <summary>See constructor.</summary>
        public double LeadSeconds { get; set; }
        /// <summary>See constructor.</summary>
        public double ScheduleAheadSeconds { get; set; }

        /// <summary>T of the next combo's opener (NaN before <see cref="Start"/>).</summary>
        public double NextOpener => _nextOpener;

        /// <summary>Seconds from the opener's T to the last hit's T, for the next combo.</summary>
        public double ComboSpanSeconds
        {
            get
            {
                double span = 0.0;
                for (int i = 1; i < _nextHits; i++) span += GapBefore(i);
                return span;
            }
        }

        /// <summary>Starts the rhythm: the first opener is at <paramref name="firstOpener"/>.</summary>
        public void Start(double firstOpener) => _nextOpener = firstOpener;

        /// <summary>
        /// Adds to <paramref name="output"/> every hit of the next combo if it is due for planning at
        /// <paramref name="now"/>, and moves on to the combo after it. Returns true when a combo was planned.
        /// Call every frame.
        /// </summary>
        public bool TryPlanCombo(double now, List<PlannedAttack> output)
        {
            if (double.IsNaN(_nextOpener)) return false;

            // Never schedule a tell in the past: skip whole combos whose Tell 1 is already due.
            while (_nextOpener - LeadSeconds < now - EPSILON)
            {
                _nextOpener += ComboSpanSeconds + ComboIntervalSeconds;
                DrawNext();
            }

            if (_nextOpener - LeadSeconds - ScheduleAheadSeconds > now + EPSILON) return false;

            _nextOpener = Plan(_nextOpener, output) + ComboIntervalSeconds;
            return true;
        }

        /// <summary>Tell 1 of the next combo as the rhythm wants it (NaN before <see cref="Start"/>).</summary>
        public double DesiredTell1 => _nextOpener - LeadSeconds;

        /// <summary>
        /// True when the next combo is due for planning at <paramref name="now"/> (its Tell 1 is at most
        /// <see cref="ScheduleAheadSeconds"/> away, or already past). Does not skip anything.
        /// </summary>
        public bool IsDue(double now) =>
            !double.IsNaN(_nextOpener) && _nextOpener - LeadSeconds - ScheduleAheadSeconds <= now + EPSILON;

        /// <summary>
        /// Plans the next combo with its Tell 1 at <paramref name="tell1"/> (granted by the attack turns, GDD 5.6) and
        /// moves the rhythm on from its last hit. Returns the T of the last hit.
        /// </summary>
        public double PlanComboAt(double tell1, List<PlannedAttack> output)
        {
            double last = Plan(tell1 + LeadSeconds, output);
            _nextOpener = last + ComboIntervalSeconds;
            return last;
        }

        /// <summary>Adds the hits of the next combo opening at <paramref name="opener"/>, draws the one after; returns the last T.</summary>
        private double Plan(double opener, List<PlannedAttack> output)
        {
            int hits = _nextHits;
            double t = opener;
            for (int i = 0; i < hits; i++)
            {
                if (i > 0) t += GapBefore(i);
                output?.Add(new PlannedAttack(t, i, i == hits - 1, i == 0, LeadSeconds + (t - opener), hits));
            }
            DrawNext();
            return t;
        }

        /// <summary>
        /// The next combo's Tell 1 comes no sooner than <paramref name="tell1NotBefore"/> (the hold after a player respawn,
        /// DEV-08); a later rhythm is kept.
        /// </summary>
        public void DelayUntil(double tell1NotBefore)
        {
            if (double.IsNaN(_nextOpener)) return;
            _nextOpener = Math.Max(_nextOpener, tell1NotBefore + LeadSeconds);
        }

        /// <summary>
        /// A Stagger runs until <paramref name="staggerEnd"/>. When it cut the combo short
        /// (<paramref name="comboInterrupted"/>), the next combo comes one interval after the Stagger; otherwise
        /// the rhythm is kept unless the next Tell 1 would fall inside the Stagger.
        /// </summary>
        public void OnStagger(double staggerEnd, bool comboInterrupted)
        {
            if (double.IsNaN(_nextOpener)) return;
            _nextOpener = comboInterrupted
                ? staggerEnd + ComboIntervalSeconds
                : Math.Max(_nextOpener, staggerEnd + LeadSeconds + ScheduleAheadSeconds);
        }
    }
}
