using System;

namespace Sightless.Player
{
    /// <summary>What a press of Tea did (GDD 2.6, 2.9; DEV-08 spec B).</summary>
    public enum DrinkOutcome
    {
        /// <summary>A charge was used; health rises over the heal time.</summary>
        Drank,
        /// <summary>As <see cref="Drank"/>, and it was the last charge (play the empty-flask sound too).</summary>
        DrankLast,
        /// <summary>Ignored: health is full. No charge used.</summary>
        DeniedFullHealth,
        /// <summary>Ignored: no charge left.</summary>
        DeniedNoCharges,
        /// <summary>Ignored: still inside the heal time of the previous drink.</summary>
        DeniedStillHealing,
        /// <summary>Ignored: the player cannot drink now (dying, returning to SafeGround, Strike, roll, Counter, hard landing).</summary>
        DeniedBusy,
        /// <summary>
        /// Dropped without a sound: something else locks the controls (a dialogue with <c>lock = yes</c>, DEV-06 Q17), like
        /// every other key while locked. Not raised through <c>DrinkDenied</c>.
        /// </summary>
        IgnoredLocked,
    }

    /// <summary>Tea tuning (GDD 2.6; DEV-08 spec B, rhythm decided 09/12/2026).</summary>
    [Serializable]
    public struct TeaSettings
    {
        /// <summary>Fraction of maximum health a drink restores. 0.6.</summary>
        public float HealFraction;
        /// <summary>Health rises evenly over this many seconds from the press. 1.0.</summary>
        public float HealSeconds;
        /// <summary>The player stands still drinking this long (no move, jump, Parry, Strike, Dodge, Tap). 0.4.</summary>
        public float LockSeconds;

        /// <summary>The values decided on 09/12/2026.</summary>
        public static TeaSettings Default => new TeaSettings { HealFraction = 0.6f, HealSeconds = 1.0f, LockSeconds = 0.4f };
    }

    /// <summary>True for the outcomes that used a charge.</summary>
    public static class DrinkOutcomes
    {
        /// <summary>True for <see cref="DrinkOutcome.Drank"/> and <see cref="DrinkOutcome.DrankLast"/>.</summary>
        public static bool Drank(this DrinkOutcome o) => o == DrinkOutcome.Drank || o == DrinkOutcome.DrankLast;
    }

    /// <summary>
    /// The Disciple's health and Tea (GDD 2.6, 2.9; DEV-08 spec A, B), as plain C# on the shared game clock so it is
    /// tested without a scene.
    /// <list type="bullet">
    /// <item>Health 0..<see cref="Max"/> (100). Every hit takes its damage: no i-frames after a hit (two wrong answers
    /// = two losses). At 0 the player is dead (<see cref="Died"/>); what happens then belongs to <see cref="PlayerLifeModel"/>.</item>
    /// <item>Tea: <see cref="TryDrink"/> uses a charge at the press, then health rises evenly by
    /// <see cref="TeaSettings.HealFraction"/> × Max over <see cref="TeaSettings.HealSeconds"/>, never above Max. Damage
    /// during that time drops the part not healed yet; the charge is not given back. A press while health is full, with
    /// no charge, inside the heal time of the previous drink, or while the caller says the player is busy does nothing.</item>
    /// <item><see cref="Orange"/> is the recoverable health of DEV-24 (always 0 for now): damage will go through one
    /// private step (<c>ApplyDamage</c>) where it and the lethal-hit guard can be added without changing this API.</item>
    /// </list>
    /// </summary>
    public sealed class PlayerHealthModel
    {
        private double _drinkTime = double.NegativeInfinity;
        private int _healTotal;
        private int _healedSoFar;
        private bool _healing;

        /// <summary>Creates a model at full health and full Tea.</summary>
        /// <param name="maxHealth">Maximum health (GDD 2.6: 100).</param>
        /// <param name="maxTeaCharges">Tea charges (GDD 2.9: 2; Vow of Direction 3).</param>
        /// <param name="tea">Tea tuning.</param>
        public PlayerHealthModel(int maxHealth = 100, int maxTeaCharges = 2, TeaSettings? tea = null)
        {
            if (maxHealth <= 0) throw new ArgumentOutOfRangeException(nameof(maxHealth));
            Max = maxHealth;
            Current = maxHealth;
            MaxTeaCharges = Math.Max(0, maxTeaCharges);
            TeaCharges = MaxTeaCharges;
            Tea = tea ?? TeaSettings.Default;
        }

        /// <summary>Health or the maximum changed: (current, max). Raised for each step of a heal.</summary>
        public event Action<int, int> HealthChanged;
        /// <summary>Charges or the maximum changed: (charges, max charges).</summary>
        public event Action<int, int> TeaChanged;
        /// <summary>Health reached 0.</summary>
        public event Action Died;

        /// <summary>Maximum health.</summary>
        public int Max { get; private set; }
        /// <summary>Current health.</summary>
        public int Current { get; private set; }
        /// <summary>Recoverable ("orange") health of DEV-24. Always 0 until then.</summary>
        public int Orange => 0;
        /// <summary>Tea charges left.</summary>
        public int TeaCharges { get; private set; }
        /// <summary>Tea charges when full.</summary>
        public int MaxTeaCharges { get; private set; }
        /// <summary>Tea tuning; may change live.</summary>
        public TeaSettings Tea { get; set; }
        /// <summary>True at 0 health.</summary>
        public bool IsDead => Current <= 0;
        /// <summary>True while a drink is still raising health.</summary>
        public bool IsHealing => _healing;
        /// <summary>Press time of the last drink (negative infinity before any).</summary>
        public double LastDrinkTime => _drinkTime;
        /// <summary>Current / Max, 0..1.</summary>
        public float Fraction => (float)Current / Max;

        /// <summary>
        /// Tea pressed at <paramref name="now"/>. <paramref name="canDrink"/> false = the player is busy (the caller
        /// decides: dying, returning to SafeGround, Strike, roll, Counter). A denied press changes nothing.
        /// </summary>
        public DrinkOutcome TryDrink(double now, bool canDrink = true)
        {
            Tick(now);
            if (!canDrink || IsDead) return DrinkOutcome.DeniedBusy;
            if (now < _drinkTime + Tea.HealSeconds) return DrinkOutcome.DeniedStillHealing;
            if (TeaCharges <= 0) return DrinkOutcome.DeniedNoCharges;
            if (Current >= Max) return DrinkOutcome.DeniedFullHealth;

            TeaCharges--;
            TeaChanged?.Invoke(TeaCharges, MaxTeaCharges);
            _drinkTime = now;
            _healTotal = (int)Math.Round(Tea.HealFraction * Max);
            _healedSoFar = 0;
            _healing = true;
            Tick(now);
            return TeaCharges == 0 ? DrinkOutcome.DrankLast : DrinkOutcome.Drank;
        }

        /// <summary>Advances a running heal to <paramref name="now"/> (call every frame).</summary>
        public void Tick(double now)
        {
            if (!_healing) return;
            double seconds = Math.Max(1e-6, Tea.HealSeconds);
            double progress = Math.Min(1.0, Math.Max(0.0, (now - _drinkTime) / seconds));
            int target = (int)Math.Floor(_healTotal * progress + 1e-9);
            int step = target - _healedSoFar;
            _healedSoFar = target;
            if (progress >= 1.0) _healing = false;
            if (step > 0) SetCurrent(Current + step);
        }

        /// <summary>
        /// Takes <paramref name="amount"/> damage at <paramref name="now"/> (an enemy hit, a pit or spikes). Drops the
        /// part of a drink not healed yet. Returns the health actually lost.
        /// </summary>
        public int Damage(int amount, double now)
        {
            if (amount <= 0 || IsDead) return 0;
            Tick(now);
            StopHealing();
            return ApplyDamage(amount);
        }

        /// <summary>
        /// The one step every damage goes through. DEV-24 adds the orange health (80% of the loss) and the lethal-hit
        /// guard here.
        /// </summary>
        private int ApplyDamage(int amount)
        {
            int before = Current;
            SetCurrent(Current - amount);
            return before - Current;
        }

        /// <summary>Drops the part of a drink not healed yet (hit, death).</summary>
        public void StopHealing()
        {
            _healing = false;
            _healTotal = 0;
            _healedSoFar = 0;
        }

        /// <summary>Restores <paramref name="amount"/> health at once, up to Max (Vow of the Moment +20). No effect when dead.</summary>
        public void Heal(int amount)
        {
            if (amount <= 0 || IsDead) return;
            SetCurrent(Current + amount);
        }

        /// <summary>
        /// Sets health to <paramref name="value"/> at once, whatever it was (a scripted event: the Prologue's falling beam,
        /// LD-01 spec E beat 7). Kept within 1..Max, so it never kills; a running heal is dropped. No effect when dead.
        /// Returns false then.
        /// </summary>
        public bool SetHealth(int value)
        {
            if (IsDead) return false;
            StopHealing();
            SetCurrent(Math.Max(1, Math.Min(Max, value)));
            return true;
        }

        /// <summary>Full health, no heal running (respawn).</summary>
        public void RestoreFull()
        {
            StopHealing();
            SetCurrent(Max);
        }

        /// <summary>Full health and full Tea (Shrine).</summary>
        public void RefillAll()
        {
            RestoreFull();
            SetTeaCharges(MaxTeaCharges);
        }

        /// <summary>Uses one charge without drinking (respawn where the player died). Returns false when none is left.</summary>
        public bool ConsumeCharge()
        {
            if (TeaCharges <= 0) return false;
            SetTeaCharges(TeaCharges - 1);
            return true;
        }

        /// <summary>Sets the charges left, 0..max (debug, Shrine).</summary>
        public void SetTeaCharges(int charges)
        {
            int clamped = Math.Max(0, Math.Min(MaxTeaCharges, charges));
            if (clamped == TeaCharges) return;
            TeaCharges = clamped;
            TeaChanged?.Invoke(TeaCharges, MaxTeaCharges);
        }

        /// <summary>
        /// Changes the number of charges when full (Vow of Direction 2 → 3). Charges left never exceed it; raising it
        /// does not fill the new charge (the Shrine does).
        /// </summary>
        public void SetMaxTeaCharges(int max)
        {
            MaxTeaCharges = Math.Max(0, max);
            TeaCharges = Math.Min(TeaCharges, MaxTeaCharges);
            TeaChanged?.Invoke(TeaCharges, MaxTeaCharges);
        }

        private void SetCurrent(int value)
        {
            int clamped = Math.Max(0, Math.Min(Max, value));
            if (clamped == Current) return;
            bool wasAlive = Current > 0;
            Current = clamped;
            HealthChanged?.Invoke(Current, Max);
            if (wasAlive && Current <= 0) Died?.Invoke();
        }
    }
}
