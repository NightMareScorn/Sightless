using System;
using UnityEngine;

namespace Sightless.Enemies
{
    /// <summary>
    /// How an enemy reacts to the player's answers: the damage windows of GDD 2.5 (GD-09, GDD v2.2).
    /// Defaults are the ordinary-enemy rules (a Strike always hurts; the windows only add the Counter and the time to strike
    /// without being hit back); a boss changes the data, not the code (DEV-07 spec H:
    /// a mid-combo Perfect only flinches it 0.5 s and it carries on with the combo).
    /// </summary>
    [Serializable]
    public struct DamageWindowSettings
    {
        [Tooltip("A Perfect on a hit that is not the last of the combo drops the rest of the combo. " +
                 "Ordinary enemies: false (DEV-28: the combo goes on). Boss (later): false, it carries on after the flinch.")]
        [SerializeField] private bool perfectCutsCombo;

        [Tooltip("Stagger after a Perfect on a hit that is not the last of the combo (s). 0 = no Stagger at all, the Perfect " +
                 "only blocks (DEV-28, ordinary enemies). Boss 0.5.")]
        [SerializeField, Min(0f)] private float midComboStaggerSeconds;

        [Tooltip("Stagger after a Perfect on the last hit (a single attack counts as the last hit) (s). GDD 2.5: 1.0.")]
        [SerializeField, Min(0f)] private float lastHitStaggerSeconds;

        [Tooltip("\"Hở\" after a Partial or a successful dodge of the last hit (s). GDD 2.5: 0.6.")]
        [SerializeField, Min(0f)] private float openingSeconds;

        [Tooltip("Outside Stagger and Opening a Strike deals 0 and plays the guarded sound (GDD v2.2 2.5: the boss rule). " +
                 "Ordinary enemies: false, every Strike deals normal damage and never interrupts them.")]
        [SerializeField] private bool guardsOutsideWindows;

        /// <summary>Creates settings for an enemy that takes damage outside the windows.</summary>
        public DamageWindowSettings(bool perfectCutsCombo, float midComboStaggerSeconds, float lastHitStaggerSeconds,
            float openingSeconds) : this(perfectCutsCombo, midComboStaggerSeconds, lastHitStaggerSeconds, openingSeconds,
            false)
        {
        }

        /// <summary>Creates settings.</summary>
        public DamageWindowSettings(bool perfectCutsCombo, float midComboStaggerSeconds, float lastHitStaggerSeconds,
            float openingSeconds, bool guardsOutsideWindows)
        {
            this.perfectCutsCombo = perfectCutsCombo;
            this.midComboStaggerSeconds = midComboStaggerSeconds;
            this.lastHitStaggerSeconds = lastHitStaggerSeconds;
            this.openingSeconds = openingSeconds;
            this.guardsOutsideWindows = guardsOutsideWindows;
        }

        /// <summary>GDD 2.5 values for ordinary enemies.</summary>
        public static DamageWindowSettings GddDefault => new DamageWindowSettings(false, 0f, 1.0f, 0.6f, false);

        /// <summary>True when a mid-combo Perfect drops the rest of the combo.</summary>
        public bool PerfectCutsCombo => perfectCutsCombo;
        /// <summary>Stagger after a mid-combo Perfect (s).</summary>
        public float MidComboStaggerSeconds => midComboStaggerSeconds;
        /// <summary>Stagger after a Perfect on the last hit (s).</summary>
        public float LastHitStaggerSeconds => lastHitStaggerSeconds;
        /// <summary>Opening after a Partial / dodge of the last hit (s).</summary>
        public float OpeningSeconds => openingSeconds;
        /// <summary>True when a Strike outside both windows is guarded (0 damage): the boss rule. False for ordinary enemies.</summary>
        public bool GuardsOutsideWindows => guardsOutsideWindows;

        /// <summary>Copy with <see cref="GuardsOutsideWindows"/> set to <paramref name="value"/>.</summary>
        public DamageWindowSettings WithGuardsOutsideWindows(bool value) =>
            new DamageWindowSettings(perfectCutsCombo, midComboStaggerSeconds, lastHitStaggerSeconds, openingSeconds, value);
    }

    /// <summary>
    /// The darts a Perfect Parry sends back (DEV-28) at a Dart Thrower (DEV-07 spec E; later also the Huntress).
    /// Only enemies that throw darts read it.
    /// </summary>
    [Serializable]
    public struct ReflectedDartsSettings
    {
        [Tooltip("Flight speed back to the thrower (u/s). GDD: 30, i.e. 0.2-0.33 s at 6-10 u (GDD 5.6).")]
        [SerializeField, Min(1f)] private float speed;
        [Tooltip("Damage when the darts arrive (bypasses the damage windows). GDD: 15.")]
        [SerializeField, Min(0)] private int damage;
        [Tooltip("Perfect to launch (s), after the peak of the cut sound. User decision Q9: 0.1.")]
        [SerializeField, Range(0f, 0.5f)] private float launchDelaySeconds;
        [Tooltip("Played when the darts leave; its pan slides from the centre to the thrower during the flight.")]
        [SerializeField] private AudioClip returnClip;
        [Tooltip("Volume of the return sound before distance attenuation (dB).")]
        [SerializeField, Range(-24f, 6f)] private float returnVolumeDb;

        /// <summary>Creates settings (no clip).</summary>
        public ReflectedDartsSettings(float speed, int damage, float launchDelaySeconds, float returnVolumeDb)
        {
            this.speed = speed;
            this.damage = damage;
            this.launchDelaySeconds = launchDelaySeconds;
            returnClip = null;
            this.returnVolumeDb = returnVolumeDb;
        }

        /// <summary>DEV-07 values.</summary>
        public static ReflectedDartsSettings GddDefault => new ReflectedDartsSettings(30f, 15, 0.1f, -4f);

        /// <summary>Flight speed (u/s).</summary>
        public float Speed => speed;
        /// <summary>Damage on arrival.</summary>
        public int Damage => damage;
        /// <summary>Perfect to launch (s).</summary>
        public float LaunchDelaySeconds => launchDelaySeconds;
        /// <summary>Return sound.</summary>
        public AudioClip ReturnClip => returnClip;
        /// <summary>Return sound volume (dB).</summary>
        public float ReturnVolumeDb => returnVolumeDb;
    }

    /// <summary>
    /// One enemy type's health and damage windows (GDD 2.5, 5.6).
    /// Assets: Assets/_Project/Data/Enemies/Enemy_*.asset.
    /// </summary>
    [CreateAssetMenu(menuName = "Sightless/Enemies/Enemy Combat Profile", fileName = "Enemy_")]
    public sealed class EnemyCombatProfile : ScriptableObject
    {
        [Tooltip("Health. GDD v2.2 5.6 (provisional): Saber Bandit 70, Spearman 80, Dart Thrower 40.")]
        [SerializeField, Min(1)] private int maxHealth = 70;

        [SerializeField] private DamageWindowSettings windows = DamageWindowSettings.GddDefault;

        [Header("Dart throwers only")]
        [SerializeField] private ReflectedDartsSettings reflectedDarts = ReflectedDartsSettings.GddDefault;

        /// <summary>Health.</summary>
        public int MaxHealth => maxHealth;

        /// <summary>Damage windows.</summary>
        public DamageWindowSettings Windows => windows;

        /// <summary>Reflected darts (Dart Thrower).</summary>
        public ReflectedDartsSettings ReflectedDarts => reflectedDarts;
    }
}
