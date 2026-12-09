using System;
using System.Collections.Generic;

namespace Sightless.Combat
{
    /// <summary>
    /// Attack turns when several enemies share a room (GDD 5.6 "Nhiều địch cùng lúc", DEV-07 S6). Plain C#, times on
    /// the shared dsp timeline, seeded random, so it is tested deterministically.
    /// <list type="bullet">
    /// <item>One enemy attacks at a time: an enemy holds the turn from the moment its combo is planned until the T of
    /// the combo's last hit (or until it is staggered, dies or leaves: <see cref="Release"/>).</item>
    /// <item>Another enemy's Tell 1 starts no earlier than <see cref="MinGapSeconds"/> (0.8 s) after that T, plus a
    /// random 0..<see cref="MaxJitterSeconds"/> (0.4 s).</item>
    /// <item>The turn goes to one of the waiting enemies at random (DEV-07 T3). The same enemy may get it again, but at most
    /// <see cref="MAX_STREAK"/> (2) turns in a row while another one waits.</item>
    /// <item>Fairness: every engaged enemy gets at least one turn in every 2N − 1 consecutive turns (N = engaged enemies:
    /// 3 → 5, 2 → 3). A waiting enemy that would otherwise break this is given the turn. An enemy that is not waiting
    /// (out of range, staggered) cannot be forced and does not hold the others up.</item>
    /// <item>An enemy alone keeps its own rhythm: when the turn goes back to the enemy that attacked last, no gap and no
    /// jitter are added.</item>
    /// </list>
    /// Usage per enemy and frame: when its next combo is due, <see cref="Request"/>; then <see cref="TryTake"/>; when
    /// granted, plan the combo at the returned Tell 1 and report its last T with <see cref="Hold"/>. An enemy is engaged
    /// from its first <see cref="Request"/> until <see cref="Disengage"/> (dead, despawned).
    /// </summary>
    public sealed class AttackTokenScheduler
    {
        /// <summary>Most turns in a row one enemy may get while another one waits (GDD 5.6, T3).</summary>
        public const int MAX_STREAK = 2;

        private readonly List<object> _waiting = new List<object>();
        private readonly List<object> _engaged = new List<object>();
        private readonly List<int> _turnsSince = new List<int>();
        private readonly List<object> _candidates = new List<object>();
        private System.Random _rng;
        private object _lastGranted;
        private int _streak;
        private object _granted;
        private double _holderLastActive = double.PositiveInfinity;
        private double _lastActive = double.NegativeInfinity;

        /// <summary>Creates a scheduler.</summary>
        /// <param name="minGapSeconds">Last T of one enemy's combo to the next enemy's Tell 1 (s). GDD 5.6: 0.8.</param>
        /// <param name="maxJitterSeconds">Random extra delay on top of the gap, 0..this (s). GDD 5.6: 0.4.</param>
        /// <param name="seed">Random seed (tests use a fixed one).</param>
        public AttackTokenScheduler(double minGapSeconds = 0.8, double maxJitterSeconds = 0.4, int seed = 0)
        {
            MinGapSeconds = minGapSeconds;
            MaxJitterSeconds = maxJitterSeconds;
            Reseed(seed);
        }

        /// <summary>See constructor. May be changed live.</summary>
        public double MinGapSeconds { get; set; }
        /// <summary>See constructor. May be changed live.</summary>
        public double MaxJitterSeconds { get; set; }
        /// <summary>The enemy holding the turn, or null.</summary>
        public object Holder { get; private set; }
        /// <summary>The enemy that attacked last (holds or held the turn), or null.</summary>
        public object LastHolder { get; private set; }
        /// <summary>Enemies waiting for the turn.</summary>
        public int WaitingCount => _waiting.Count;
        /// <summary>Enemies taking part in the turns (N of the 2N − 1 fairness window).</summary>
        public int EngagedCount => _engaged.Count;
        /// <summary>Every engaged enemy gets a turn within this many consecutive turns: 2N − 1.</summary>
        public int FairnessWindow => Math.Max(1, 2 * _engaged.Count - 1);

        /// <summary>Restarts the random sequence.</summary>
        public void Reseed(int seed) => _rng = new System.Random(seed);

        /// <summary>True when <paramref name="enemy"/> is waiting.</summary>
        public bool IsWaiting(object enemy) => _waiting.Contains(enemy);

        /// <summary>
        /// <paramref name="enemy"/> wants to attack (and is engaged from now on). Calling again while it waits changes
        /// nothing.
        /// </summary>
        public void Request(object enemy)
        {
            if (enemy == null) return;
            if (!_engaged.Contains(enemy))
            {
                _engaged.Add(enemy);
                _turnsSince.Add(0);
            }
            if (!_waiting.Contains(enemy)) _waiting.Add(enemy);
        }

        /// <summary>
        /// Asks for the turn at <paramref name="now"/>. Returns true when <paramref name="enemy"/> gets it, with the
        /// earliest Tell 1 it may use: never before <paramref name="desiredTell1"/> (its own rhythm), never sooner than
        /// <paramref name="scheduleAhead"/> from now (PlayScheduled needs the lead), and, after another enemy, not
        /// before that enemy's last T + gap + jitter.
        /// </summary>
        public bool TryTake(object enemy, double now, double desiredTell1, double scheduleAhead, out double tell1)
        {
            tell1 = double.NaN;
            if (Holder != null)
            {
                if (now < _holderLastActive) return false; // the holder's combo has not landed yet
                LastHolder = Holder;
                _lastActive = _holderLastActive;
                Holder = null;
            }

            if (_granted == null) _granted = Pick();
            if (!ReferenceEquals(_granted, enemy)) return false;

            tell1 = Math.Max(desiredTell1, now + scheduleAhead);
            bool afterAnother = LastHolder != null && !ReferenceEquals(LastHolder, enemy);
            if (afterAnother)
                tell1 = Math.Max(tell1, _lastActive + MinGapSeconds + _rng.NextDouble() * MaxJitterSeconds);

            _waiting.Remove(enemy);
            CountTurn(enemy);
            _granted = null;
            Holder = enemy;
            LastHolder = enemy;
            _holderLastActive = double.PositiveInfinity; // until Hold
            return true;
        }

        /// <summary>The holder planned its combo: it keeps the turn until <paramref name="lastActiveTime"/> (T of the last hit).</summary>
        public void Hold(object enemy, double lastActiveTime)
        {
            if (ReferenceEquals(enemy, Holder)) _holderLastActive = lastActiveTime;
        }

        /// <summary>
        /// <paramref name="enemy"/> gives the turn back early (staggered, dead, despawned) and stops waiting. The gap
        /// for the next enemy counts from <paramref name="now"/> or the combo's last T, whichever is earlier.
        /// </summary>
        public void Release(object enemy, double now)
        {
            _waiting.Remove(enemy);
            if (ReferenceEquals(_granted, enemy)) _granted = null;
            if (!ReferenceEquals(Holder, enemy)) return;
            LastHolder = enemy;
            _lastActive = Math.Min(_holderLastActive, now);
            Holder = null;
        }

        /// <summary>
        /// <paramref name="enemy"/> leaves the fight (dead, despawned): <see cref="Release"/>, and it no longer counts
        /// toward N.
        /// </summary>
        public void Disengage(object enemy, double now)
        {
            Release(enemy, now);
            int i = _engaged.IndexOf(enemy);
            if (i < 0) return;
            _engaged.RemoveAt(i);
            _turnsSince.RemoveAt(i);
        }

        /// <summary>Turns granted to others since <paramref name="enemy"/> last had one (0 if never engaged).</summary>
        public int TurnsSince(object enemy)
        {
            int i = _engaged.IndexOf(enemy);
            return i >= 0 ? _turnsSince[i] : 0;
        }

        /// <summary>Forgets every turn (room reset).</summary>
        public void Clear()
        {
            _waiting.Clear();
            _engaged.Clear();
            _turnsSince.Clear();
            _lastGranted = null;
            _streak = 0;
            _granted = null;
            Holder = null;
            LastHolder = null;
            _holderLastActive = double.PositiveInfinity;
            _lastActive = double.NegativeInfinity;
        }

        /// <summary>
        /// The pick (T3): a waiting enemy about to fall out of the 2N − 1 window gets the turn (the one waiting longest
        /// in turns if several); otherwise a uniform random waiting enemy, leaving out the last one after
        /// <see cref="MAX_STREAK"/> turns in a row when anyone else waits.
        /// </summary>
        private object Pick()
        {
            if (_waiting.Count == 0) return null;

            int window = FairnessWindow;
            object forced = null;
            int worst = -1;
            foreach (object e in _waiting)
            {
                int since = TurnsSince(e);
                if (since >= window - 1 && since > worst)
                {
                    forced = e;
                    worst = since;
                }
            }
            if (forced != null) return forced;

            bool capped = _streak >= MAX_STREAK && _lastGranted != null;
            _candidates.Clear();
            foreach (object e in _waiting)
                if (!capped || !ReferenceEquals(e, _lastGranted)) _candidates.Add(e);
            if (_candidates.Count == 0) _candidates.AddRange(_waiting); // alone: keeps its own rhythm
            return _candidates[_rng.Next(_candidates.Count)];
        }

        private void CountTurn(object enemy)
        {
            for (int i = 0; i < _engaged.Count; i++) _turnsSince[i]++;
            int j = _engaged.IndexOf(enemy);
            if (j >= 0) _turnsSince[j] = 0;
            _streak = ReferenceEquals(enemy, _lastGranted) ? _streak + 1 : 1;
            _lastGranted = enemy;
        }
    }
}
