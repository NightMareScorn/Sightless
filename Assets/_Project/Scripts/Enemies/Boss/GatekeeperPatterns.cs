using System;
using System.Collections.Generic;

namespace Sightless.Enemies
{
    /// <summary>One hit of a Gatekeeper combo (DEV-15). The value is carried by <see cref="PlannedAttack.Kind"/>.</summary>
    public enum GatekeeperHit
    {
        /// <summary>Saber slash: Parry, front 2 u.</summary>
        Slash = 0,
        /// <summary>Spear thrust: Parry, front 3 u.</summary>
        Thrust = 1,
        /// <summary>A volley of three darts: Parry, thrown, up to 8 u.</summary>
        Darts = 2,
        /// <summary>The dangerous heavy blow: Dodge only, 40 damage, front 2.5 u. Always the last hit.</summary>
        Heavy = 3,
    }

    /// <summary>One entry of the weighted pattern list (GDD 5.7, DEV-15 §3).</summary>
    public readonly struct GatekeeperPattern
    {
        /// <summary>The hits in order (2 or 3).</summary>
        public readonly GatekeeperHit[] Hits;
        /// <summary>Weight in the pick.</summary>
        public readonly int Weight;

        /// <summary>Creates a pattern.</summary>
        public GatekeeperPattern(int weight, params GatekeeperHit[] hits)
        {
            Weight = weight;
            Hits = hits;
        }

        /// <summary>True when the first hit is a Darts volley (the boss then keeps its distance).</summary>
        public bool OpensWithDarts => Hits.Length > 0 && Hits[0] == GatekeeperHit.Darts;

        /// <summary>
        /// The rules of the list: 2 or 3 hits, a Heavy only as the last hit, Darts only as the first or the last hit.
        /// </summary>
        public bool IsValid
        {
            get
            {
                if (Hits == null || Hits.Length < 2 || Hits.Length > 3 || Weight <= 0) return false;
                for (int i = 0; i < Hits.Length; i++)
                {
                    bool last = i == Hits.Length - 1;
                    if (Hits[i] == GatekeeperHit.Heavy && !last) return false;
                    if (Hits[i] == GatekeeperHit.Darts && i != 0 && !last) return false;
                }
                return true;
            }
        }
    }

    /// <summary>The ten patterns of the Gatekeeper and the picker that chooses among them.</summary>
    public static class GatekeeperPatterns
    {
        private const GatekeeperHit S = GatekeeperHit.Slash, T = GatekeeperHit.Thrust, D = GatekeeperHit.Darts,
            H = GatekeeperHit.Heavy;

        /// <summary>The list, in the order of the design table (index + 1 = the pattern number).</summary>
        public static readonly GatekeeperPattern[] All =
        {
            new GatekeeperPattern(3, S, S),
            new GatekeeperPattern(2, S, S, S),
            new GatekeeperPattern(2, T, T),
            new GatekeeperPattern(2, S, T, S),
            new GatekeeperPattern(2, D, S, S),
            new GatekeeperPattern(2, S, S, D),
            new GatekeeperPattern(2, S, H),
            new GatekeeperPattern(2, S, S, H),
            new GatekeeperPattern(1, T, H),
            new GatekeeperPattern(1, D, S, H),
        };
    }

    /// <summary>
    /// Weighted pick of the next pattern (GDD 5.7; DEV-15 §3): the same seed gives the same sequence, and a pattern never
    /// comes three times in a row (after two equal picks that one is left out of the next).
    /// </summary>
    public sealed class GatekeeperPatternPicker
    {
        private readonly GatekeeperPattern[] _patterns;
        private readonly Random _rng;
        private int _last = -1;
        private int _beforeLast = -1;
        private int _savedLast = -1;
        private int _savedBeforeLast = -1;

        /// <summary>Creates a picker over <paramref name="patterns"/> (default: <see cref="GatekeeperPatterns.All"/>).</summary>
        public GatekeeperPatternPicker(int seed) : this(seed, null) { }

        /// <summary>Creates a picker over a given list (tests).</summary>
        public GatekeeperPatternPicker(int seed, IReadOnlyList<GatekeeperPattern> patterns)
        {
            _patterns = new GatekeeperPattern[patterns?.Count ?? GatekeeperPatterns.All.Length];
            for (int i = 0; i < _patterns.Length; i++) _patterns[i] = patterns != null ? patterns[i] : GatekeeperPatterns.All[i];
            _rng = new Random(seed);
        }

        /// <summary>The pattern at <paramref name="index"/>.</summary>
        public GatekeeperPattern Pattern(int index) => _patterns[index];

        /// <summary>Index of the next pattern.</summary>
        public int Next() => Draw(false);

        /// <summary>
        /// Takes back the pick <see cref="Next"/> made last (it was not played) and draws again among the patterns that open
        /// with Darts only, by their weights. The "never three in a row" rule still applies; if it leaves no Darts opener,
        /// any allowed pattern is drawn.
        /// </summary>
        public int NextDartsOpener()
        {
            _last = _savedLast;
            _beforeLast = _savedBeforeLast;
            return Draw(true);
        }

        private int Draw(bool dartsOnly)
        {
            int excluded = _last >= 0 && _last == _beforeLast ? _last : -1;
            if (dartsOnly && !AnyAllowed(excluded, true)) dartsOnly = false;
            int total = 0;
            for (int i = 0; i < _patterns.Length; i++)
                if (Allowed(i, excluded, dartsOnly)) total += _patterns[i].Weight;
            int roll = _rng.Next(total);
            int pick = -1;
            for (int i = 0; i < _patterns.Length; i++)
            {
                if (!Allowed(i, excluded, dartsOnly)) continue;
                pick = i;
                if (roll < _patterns[i].Weight) break;
                roll -= _patterns[i].Weight;
            }
            _savedLast = _last;
            _savedBeforeLast = _beforeLast;
            _beforeLast = _last;
            _last = pick;
            return pick;
        }

        private bool Allowed(int i, int excluded, bool dartsOnly) =>
            i != excluded && (!dartsOnly || _patterns[i].OpensWithDarts);

        private bool AnyAllowed(int excluded, bool dartsOnly)
        {
            for (int i = 0; i < _patterns.Length; i++)
                if (Allowed(i, excluded, dartsOnly)) return true;
            return false;
        }
    }
}
