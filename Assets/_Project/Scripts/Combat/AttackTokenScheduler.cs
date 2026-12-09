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
    /// <item>The turn goes to one of the waiting enemies at random, weighted toward the one that has waited longest; the
    /// enemy that attacked last never gets it twice in a row while another one waits. No fixed round.</item>
    /// <item>An enemy alone keeps its own rhythm: when the turn goes back to the enemy that attacked last, no gap and no
    /// jitter are added.</item>
    /// </list>
    /// Usage per enemy and frame: when its next combo is due, <see cref="Request"/>; then <see cref="TryTake"/>; when
    /// granted, plan the combo at the returned Tell 1 and report its last T with <see cref="Hold"/>.
    /// </summary>
    public sealed class AttackTokenScheduler
    {
        /// <summary>Weight every waiting enemy has before any waiting time counts (s).</summary>
        private const double BASE_WEIGHT_SECONDS = 0.25;

        private readonly List<object> _waiting = new List<object>();
        private readonly List<double> _since = new List<double>();
        private System.Random _rng;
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

        /// <summary>Restarts the random sequence.</summary>
        public void Reseed(int seed) => _rng = new System.Random(seed);

        /// <summary>True when <paramref name="enemy"/> is waiting.</summary>
        public bool IsWaiting(object enemy) => _waiting.Contains(enemy);

        /// <summary>
        /// <paramref name="enemy"/> wants to attack; it has wanted to since <paramref name="since"/>. Calling again
        /// while it waits changes nothing.
        /// </summary>
        public void Request(object enemy, double since)
        {
            if (enemy == null || _waiting.Contains(enemy)) return;
            _waiting.Add(enemy);
            _since.Add(since);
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

            if (_granted == null) _granted = Pick(now);
            if (!ReferenceEquals(_granted, enemy)) return false;

            tell1 = Math.Max(desiredTell1, now + scheduleAhead);
            bool afterAnother = LastHolder != null && !ReferenceEquals(LastHolder, enemy);
            if (afterAnother)
                tell1 = Math.Max(tell1, _lastActive + MinGapSeconds + _rng.NextDouble() * MaxJitterSeconds);

            int i = _waiting.IndexOf(enemy);
            if (i >= 0)
            {
                _waiting.RemoveAt(i);
                _since.RemoveAt(i);
            }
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
            int i = _waiting.IndexOf(enemy);
            if (i >= 0)
            {
                _waiting.RemoveAt(i);
                _since.RemoveAt(i);
            }
            if (ReferenceEquals(_granted, enemy)) _granted = null;
            if (!ReferenceEquals(Holder, enemy)) return;
            LastHolder = enemy;
            _lastActive = Math.Min(_holderLastActive, now);
            Holder = null;
        }

        /// <summary>Forgets every turn (room reset).</summary>
        public void Clear()
        {
            _waiting.Clear();
            _since.Clear();
            _granted = null;
            Holder = null;
            LastHolder = null;
            _holderLastActive = double.PositiveInfinity;
            _lastActive = double.NegativeInfinity;
        }

        /// <summary>
        /// Weighted random pick: weight = waited seconds + <see cref="BASE_WEIGHT_SECONDS"/>. The last attacker is left
        /// out while anyone else waits.
        /// </summary>
        private object Pick(double now)
        {
            if (_waiting.Count == 0) return null;
            bool othersWait = false;
            for (int i = 0; i < _waiting.Count; i++)
                if (!ReferenceEquals(_waiting[i], LastHolder)) othersWait = true;

            double total = 0.0;
            for (int i = 0; i < _waiting.Count; i++)
                if (!othersWait || !ReferenceEquals(_waiting[i], LastHolder)) total += Weight(i, now);

            double roll = _rng.NextDouble() * total;
            object last = null;
            for (int i = 0; i < _waiting.Count; i++)
            {
                if (othersWait && ReferenceEquals(_waiting[i], LastHolder)) continue;
                last = _waiting[i];
                roll -= Weight(i, now);
                if (roll < 0.0) return _waiting[i];
            }
            return last;
        }

        private double Weight(int i, double now) => Math.Max(0.0, now - _since[i]) + BASE_WEIGHT_SECONDS;
    }
}
