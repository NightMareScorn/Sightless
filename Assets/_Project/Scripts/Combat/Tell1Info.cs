using System.Collections.Generic;

namespace Sightless.Combat
{
    /// <summary>
    /// A Tell 1 that started sounding (DEV-06 spec D, <see cref="CombatDirector.Tell1Started"/>): who, which attack (its
    /// <see cref="AttackSpec.CorrectResponse"/> says the weapon: Parry = Saber, Dodge = Spear, Strike = Darts), from which
    /// side of the player (fixed when the combo was planned), and the cue's dsp start time.
    /// </summary>
    public readonly struct Tell1Info
    {
        /// <summary>The enemy.</summary>
        public readonly IStrikeTarget Source;
        /// <summary>The attack.</summary>
        public readonly AttackSpec Spec;
        /// <summary>Side of the player the attack comes from.</summary>
        public readonly CombatSide Side;
        /// <summary>When the Tell 1 cue starts, dsp seconds.</summary>
        public readonly double DspTime;

        /// <summary>Creates an event.</summary>
        public Tell1Info(IStrikeTarget source, AttackSpec spec, CombatSide side, double dspTime)
        {
            Source = source;
            Spec = spec;
            Side = side;
            DspTime = dspTime;
        }

        /// <summary>Debug text, e.g. "Saber Bandit Saber from L at 12.345".</summary>
        public override string ToString() =>
            $"{Source?.DisplayName ?? "?"} {Spec.Name} from {Side.ToLetter()} at {DspTime:0.000}";
    }

    /// <summary>
    /// Tell 1 cues scheduled ahead, released when their start time comes (DEV-06 spec D): an enemy adds each Tell 1 when it
    /// schedules it and asks every frame which ones have started, so the event fires when the sound begins, not when it is
    /// scheduled. A cue cancelled before it starts is never released. Pure.
    /// </summary>
    /// <typeparam name="T">What is released (e.g. <see cref="Tell1Info"/>).</typeparam>
    public sealed class Tell1Announcer<T>
    {
        private readonly List<(int key, double start, T payload)> _pending = new List<(int, double, T)>();
        private int _nextKey = 1;

        /// <summary>Tells waiting for their start time.</summary>
        public int PendingCount => _pending.Count;

        /// <summary>Adds a tell starting at <paramref name="startTime"/>; returns its key for <see cref="Cancel"/>.</summary>
        public int Add(double startTime, T payload)
        {
            int key = _nextKey++;
            _pending.Add((key, startTime, payload));
            return key;
        }

        /// <summary>Drops the tell with <paramref name="key"/> if it has not been released. Returns true if it was pending.</summary>
        public bool Cancel(int key)
        {
            for (int i = 0; i < _pending.Count; i++)
            {
                if (_pending[i].key != key) continue;
                _pending.RemoveAt(i);
                return true;
            }
            return false;
        }

        /// <summary>Drops every pending tell.</summary>
        public void Clear() => _pending.Clear();

        /// <summary>
        /// Moves every tell with start ≤ <paramref name="now"/> to <paramref name="due"/>, earliest first; each is released
        /// once. Returns how many.
        /// </summary>
        public int TakeDue(double now, List<T> due)
        {
            int n = 0;
            while (true)
            {
                int best = -1;
                for (int i = 0; i < _pending.Count; i++)
                    if (_pending[i].start <= now + 1e-9 && (best < 0 || _pending[i].start < _pending[best].start)) best = i;
                if (best < 0) return n;
                due?.Add(_pending[best].payload);
                _pending.RemoveAt(best);
                n++;
            }
        }
    }
}
