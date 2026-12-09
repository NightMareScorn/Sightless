using System;
using System.Collections.Generic;
using Sightless.Combat;

namespace Sightless.Enemies
{
    /// <summary>
    /// The attacks an enemy has registered with the <see cref="CombatResolver"/> and not yet seen
    /// resolved, each with the enemy's own data (scheduled cues, etc.). Pure logic, so the enemy's
    /// bookkeeping can be tested without a scene.
    /// <para>
    /// Only a real judgement ends an attack: Perfect, Partial, Hit or Miss (out of reach). A <see cref="CombatResult.Whiff"/>
    /// can carry the attack the press was too early for; that attack is still coming, so it stays
    /// live (DEV-05 bug: removing it reset the enemy to idle and hid it from the stagger cancel).
    /// </para>
    /// </summary>
    /// <typeparam name="T">Enemy data stored with each attack.</typeparam>
    public sealed class LiveAttackTracker<T>
    {
        private readonly List<IncomingAttack> _attacks = new List<IncomingAttack>();
        private readonly List<T> _payloads = new List<T>();

        /// <summary>Number of live attacks.</summary>
        public int Count => _attacks.Count;

        /// <summary>Live attack at <paramref name="index"/>.</summary>
        public IncomingAttack AttackAt(int index) => _attacks[index];

        /// <summary>Data stored with the live attack at <paramref name="index"/>.</summary>
        public T PayloadAt(int index) => _payloads[index];

        /// <summary>True while <paramref name="attack"/> is live.</summary>
        public bool Contains(IncomingAttack attack) => _attacks.Contains(attack);

        /// <summary>True for the results that end an attack (Perfect, Partial, Hit, Miss).</summary>
        public static bool EndsAttack(CombatResult result) =>
            result == CombatResult.Perfect || result == CombatResult.Partial || result == CombatResult.Hit
            || result == CombatResult.Miss;

        /// <summary>Starts tracking an attack.</summary>
        public void Add(IncomingAttack attack, T payload)
        {
            if (attack == null) throw new ArgumentNullException(nameof(attack));
            _attacks.Add(attack);
            _payloads.Add(payload);
        }

        /// <summary>
        /// Applies a judgement. Removes the judged attack only when the result ends it.
        /// Returns true if an attack was removed.
        /// </summary>
        public bool OnJudged(in JudgementRecord record)
        {
            if (!EndsAttack(record.Result) || record.Attack == null) return false;
            int i = _attacks.IndexOf(record.Attack);
            if (i < 0) return false;
            _attacks.RemoveAt(i);
            _payloads.RemoveAt(i);
            return true;
        }

        /// <summary>
        /// Calls <paramref name="cancel"/> for every live attack, then forgets them all
        /// (stagger, death, disable). Returns true if there was any.
        /// </summary>
        public bool CancelAll(Action<IncomingAttack, T> cancel)
        {
            if (_attacks.Count == 0) return false;
            for (int i = 0; i < _attacks.Count; i++) cancel?.Invoke(_attacks[i], _payloads[i]);
            _attacks.Clear();
            _payloads.Clear();
            return true;
        }
    }
}
