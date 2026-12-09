using System;
using System.Collections.Generic;

namespace Sightless.Combat
{
    /// <summary>
    /// Attack turns when several enemies share a room (GDD 5.6 "Nhiều địch cùng lúc", DEV-07 S6, U1). Plain C#, times on
    /// the shared dsp timeline, seeded random, so it is tested deterministically.
    /// <list type="bullet">
    /// <item>One enemy attacks at a time: an enemy holds the turn from the moment its combo is planned until the T of
    /// the combo's last hit (or until it is staggered, dies or leaves: <see cref="Release"/>).</item>
    /// <item>With two or more engaged enemies (<see cref="DecidesTurns"/>) this scheduler decides who attacks next, in
    /// <b>blocks of 2N − 1 turns</b> (N = engaged enemies: 3 → 5, 2 → 3). In a block every enemy gets 2 turns except
    /// one, picked at random, which gets 1; the turns of one enemy are next to each other and the order of the enemies
    /// is random (e.g. <c>Spear Spear | Saber | Darts Darts</c>). A block never opens with the enemy that had the last
    /// turn, so nobody gets more than <see cref="MAX_STREAK"/> (2) turns in a row.</item>
    /// <item>The enemy whose turn it is attacks as soon as allowed, not on its own rhythm: its Tell 1 comes
    /// <see cref="MinGapSeconds"/> (0.8 s) after the previous combo's last T, plus a random 0..<see cref="MaxJitterSeconds"/>
    /// (0.4 s) when the enemy changes. Two turns in a row of one enemy: the gap, no jitter.</item>
    /// <item>When the engaged enemies change (one dies, is switched off or on, or the Dart Thrower is out of range) a new
    /// block for the new N starts at the next turn. A turn cut short by a Stagger counts as done.</item>
    /// <item>A Stagger keeps the block (V2): the staggered enemy's turn counts as done and, if the block gives it the next
    /// turn too, that turn's Tell 1 comes no sooner than the end of the Stagger plus the gap (<see cref="RestUntil"/>).</item>
    /// <item>An enemy alone (N = 1) keeps its own rhythm: its desired Tell 1 is used, and after its own turn no gap
    /// and no jitter are added.</item>
    /// </list>
    /// Usage per enemy and frame: <see cref="Engage"/> while it takes part (alive, in range; <see cref="Disengage"/> when
    /// not), then <see cref="TryTake"/>; when granted, plan the combo at the returned Tell 1 and report its last T with
    /// <see cref="Hold"/>.
    /// </summary>
    public sealed class AttackTokenScheduler
    {
        /// <summary>Most turns in a row one enemy may get while another one is engaged (GDD 5.6).</summary>
        public const int MAX_STREAK = 2;

        private readonly List<object> _engaged = new List<object>();
        private readonly List<object> _block = new List<object>();
        private readonly List<object> _order = new List<object>();
        private readonly Dictionary<object, double> _restUntil = new Dictionary<object, double>();
        private System.Random _rng;
        private int _blockPos;
        private bool _rebuild = true;
        private object _lastGranted;
        private double _holderLastActive = double.PositiveInfinity;
        private double _lastActive = double.NegativeInfinity;

        /// <summary>Creates a scheduler.</summary>
        /// <param name="minGapSeconds">Last T of one combo to the next combo's Tell 1 (s). GDD 5.6: 0.8.</param>
        /// <param name="maxJitterSeconds">Random extra delay on top of the gap when the enemy changes, 0..this (s). GDD 5.6: 0.4.</param>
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
        /// <summary>Enemies taking part in the turns (N).</summary>
        public int EngagedCount => _engaged.Count;
        /// <summary>Turns per block: 2N − 1 (at least 1).</summary>
        public int BlockSize => Math.Max(1, 2 * _engaged.Count - 1);
        /// <summary>True when the scheduler picks who attacks (N ≥ 2); otherwise the lone enemy keeps its rhythm.</summary>
        public bool DecidesTurns => _engaged.Count >= 2;
        /// <summary>The current block, in turn order (empty before the first turn with N ≥ 2).</summary>
        public IReadOnlyList<object> Block => _block;
        /// <summary>Turns of <see cref="Block"/> already given.</summary>
        public int BlockPosition => _blockPos;

        /// <summary>
        /// The enemy the current block gives the next turn to, or null when the next turn starts a new block (block used
        /// up, or the engaged enemies changed). A Stagger does not change it (DEV-07 V2).
        /// </summary>
        public object NextInBlock => !DecidesTurns || _rebuild || _blockPos >= _block.Count ? null : _block[_blockPos];

        /// <summary>Restarts the random sequence.</summary>
        public void Reseed(int seed) => _rng = new System.Random(seed);

        /// <summary>True when <paramref name="enemy"/> takes part in the turns.</summary>
        public bool IsEngaged(object enemy) => _engaged.Contains(enemy);

        /// <summary>
        /// True while <paramref name="enemy"/> holds the turn and its combo has not landed yet (last T after
        /// <paramref name="now"/>, or not reported yet).
        /// </summary>
        public bool IsHolding(object enemy, double now) => ReferenceEquals(Holder, enemy) && now < _holderLastActive;

        /// <summary>
        /// <paramref name="enemy"/> takes part in the turns from now on (counts toward N). Calling again changes nothing.
        /// A new enemy makes the next turn start a new block.
        /// </summary>
        public void Engage(object enemy)
        {
            if (enemy == null || _engaged.Contains(enemy)) return;
            _engaged.Add(enemy);
            _rebuild = true;
        }

        /// <summary>
        /// Asks for the turn at <paramref name="now"/> (engages <paramref name="enemy"/> if needed). Returns true when
        /// <paramref name="enemy"/> gets it, with the Tell 1 it must use: never sooner than <paramref name="scheduleAhead"/>
        /// from now (PlayScheduled needs the lead); not before the previous combo's last T + gap (+ jitter when the enemy
        /// changes); and, for an enemy alone, not before <paramref name="desiredTell1"/> (its own rhythm).
        /// </summary>
        public bool TryTake(object enemy, double now, double desiredTell1, double scheduleAhead, out double tell1)
        {
            tell1 = double.NaN;
            if (enemy == null) return false;
            Engage(enemy);
            if (Holder != null)
            {
                if (now < _holderLastActive) return false; // the holder's combo has not landed yet
                LastHolder = Holder;
                _lastActive = _holderLastActive;
                Holder = null;
            }

            bool decides = DecidesTurns;
            if (decides)
            {
                if (_rebuild || _blockPos >= _block.Count) BuildBlock();
                if (!ReferenceEquals(_block[_blockPos], enemy)) return false;
            }

            tell1 = now + scheduleAhead;
            if (!decides && !double.IsNaN(desiredTell1)) tell1 = Math.Max(tell1, desiredTell1);
            if (LastHolder != null)
            {
                if (!ReferenceEquals(LastHolder, enemy))
                    tell1 = Math.Max(tell1, _lastActive + MinGapSeconds + _rng.NextDouble() * MaxJitterSeconds);
                else if (decides)
                    tell1 = Math.Max(tell1, _lastActive + MinGapSeconds);
            }

            if (_restUntil.TryGetValue(enemy, out double rest))
            {
                _restUntil.Remove(enemy);
                if (decides) tell1 = Math.Max(tell1, rest + MinGapSeconds);
            }

            if (decides) _blockPos++;
            _lastGranted = enemy;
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
        /// <paramref name="enemy"/> gives the turn back early (staggered, dead, despawned): its turn counts as done. The
        /// gap for the next turn counts from <paramref name="now"/> or the combo's last T, whichever is earlier.
        /// </summary>
        public void Release(object enemy, double now)
        {
            if (!ReferenceEquals(Holder, enemy)) return;
            LastHolder = enemy;
            _lastActive = Math.Min(_holderLastActive, now);
            Holder = null;
        }

        /// <summary>
        /// <paramref name="enemy"/> cannot attack before <paramref name="until"/> (the end of its Stagger): with two or more
        /// enemies its next turn's Tell 1 comes no sooner than <paramref name="until"/> + the gap (GDD 5.6, DEV-07 V2). The
        /// block is not changed: whose turn is next stays as it was.
        /// </summary>
        public void RestUntil(object enemy, double until)
        {
            if (enemy != null) _restUntil[enemy] = until;
        }

        /// <summary>
        /// <paramref name="enemy"/> leaves the turns (dead, despawned, out of range): <see cref="Release"/>, it no longer
        /// counts toward N, and the next turn starts a new block.
        /// </summary>
        public void Disengage(object enemy, double now)
        {
            Release(enemy, now);
            _restUntil.Remove(enemy);
            if (_engaged.Remove(enemy)) _rebuild = true;
        }

        /// <summary>Forgets every turn (room reset).</summary>
        public void Clear()
        {
            _engaged.Clear();
            _restUntil.Clear();
            _block.Clear();
            _blockPos = 0;
            _rebuild = true;
            _lastGranted = null;
            Holder = null;
            LastHolder = null;
            _holderLastActive = double.PositiveInfinity;
            _lastActive = double.NegativeInfinity;
        }

        /// <summary>
        /// A new block of 2N − 1 turns: one random enemy gets 1 turn, the others 2, grouped, in random order; it never
        /// opens with the enemy that had the last turn.
        /// </summary>
        private void BuildBlock()
        {
            _rebuild = false;
            _blockPos = 0;
            _block.Clear();
            int n = _engaged.Count;
            if (n == 0) return;

            _order.Clear();
            _order.AddRange(_engaged);
            for (int i = n - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                (_order[i], _order[j]) = (_order[j], _order[i]);
            }
            if (n >= 2 && ReferenceEquals(_order[0], _lastGranted))
            {
                int j = 1 + _rng.Next(n - 1);
                (_order[0], _order[j]) = (_order[j], _order[0]);
            }

            object single = _engaged[_rng.Next(n)];
            foreach (object e in _order)
            {
                _block.Add(e);
                if (n >= 2 && !ReferenceEquals(e, single)) _block.Add(e);
            }
        }
    }
}
