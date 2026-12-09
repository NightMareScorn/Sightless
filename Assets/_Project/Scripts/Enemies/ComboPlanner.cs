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

        /// <summary>Creates a planned attack.</summary>
        public PlannedAttack(double activeTime, int index, bool isLastHit, bool playsTell1, double leadFromTell1)
        {
            ActiveTime = activeTime;
            Index = index;
            IsLastHit = isLastHit;
            PlaysTell1 = playsTell1;
            LeadFromTell1 = leadFromTell1;
        }
    }

    /// <summary>
    /// When a standing enemy attacks (GDD 5.6), as plain C#: combos of one or more hits repeated on a fixed
    /// interval. A whole combo is planned at once, <see cref="ScheduleAheadSeconds"/> before its Tell 1, so the
    /// tells can be handed to PlayScheduled. A combo whose Tell 1 is already in the past (hitch, pause, a
    /// Stagger) is skipped whole: a hit is never played without the Tell 1 that announces it.
    /// </summary>
    public sealed class ComboPlanner
    {
        private const double EPSILON = 1e-9;

        private readonly double[] _gaps;
        private double _nextOpener = double.NaN;

        /// <summary>Creates a planner.</summary>
        /// <param name="gapsSeconds">Gaps between consecutive hits of a combo (empty = single attack).</param>
        /// <param name="comboIntervalSeconds">Last hit of a combo to the opener of the next (s).</param>
        /// <param name="leadSeconds">Tell 1 to the opener's T (s).</param>
        /// <param name="scheduleAheadSeconds">How far ahead of Tell 1 a combo is planned (s).</param>
        public ComboPlanner(IReadOnlyList<double> gapsSeconds, double comboIntervalSeconds, double leadSeconds,
            double scheduleAheadSeconds)
        {
            _gaps = new double[gapsSeconds?.Count ?? 0];
            for (int i = 0; i < _gaps.Length; i++) _gaps[i] = gapsSeconds[i];
            ComboIntervalSeconds = comboIntervalSeconds;
            LeadSeconds = leadSeconds;
            ScheduleAheadSeconds = scheduleAheadSeconds;
        }

        /// <summary>Hits per combo.</summary>
        public int HitsPerCombo => _gaps.Length + 1;
        /// <summary>See constructor.</summary>
        public double ComboIntervalSeconds { get; set; }
        /// <summary>See constructor.</summary>
        public double LeadSeconds { get; set; }
        /// <summary>See constructor.</summary>
        public double ScheduleAheadSeconds { get; set; }

        /// <summary>T of the next combo's opener (NaN before <see cref="Start"/>).</summary>
        public double NextOpener => _nextOpener;

        /// <summary>Seconds from the opener's T to the last hit's T.</summary>
        public double ComboSpanSeconds
        {
            get
            {
                double span = 0.0;
                foreach (double g in _gaps) span += g;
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
            while (_nextOpener - LeadSeconds < now - EPSILON) _nextOpener += ComboSpanSeconds + ComboIntervalSeconds;

            if (_nextOpener - LeadSeconds - ScheduleAheadSeconds > now + EPSILON) return false;

            double t = _nextOpener;
            for (int i = 0; i < HitsPerCombo; i++)
            {
                if (i > 0) t += _gaps[i - 1];
                output?.Add(new PlannedAttack(t, i, i == HitsPerCombo - 1, i == 0, LeadSeconds + (t - _nextOpener)));
            }
            _nextOpener = t + ComboIntervalSeconds;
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
            double opener = tell1 + LeadSeconds;
            double t = opener;
            for (int i = 0; i < HitsPerCombo; i++)
            {
                if (i > 0) t += _gaps[i - 1];
                output?.Add(new PlannedAttack(t, i, i == HitsPerCombo - 1, i == 0, LeadSeconds + (t - opener)));
            }
            _nextOpener = t + ComboIntervalSeconds;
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
