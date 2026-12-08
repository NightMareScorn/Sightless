using System;
using UnityEngine;

namespace Sightless.Enemies
{
    /// <summary>
    /// How an enemy reacts to the player's answers: the damage windows of GDD 2.5 (GD-09).
    /// Defaults are the ordinary-enemy rules; a boss changes the data, not the code (DEV-07 spec H:
    /// a mid-combo Perfect only flinches it 0.5 s and it carries on with the combo).
    /// </summary>
    [Serializable]
    public struct DamageWindowSettings
    {
        [Tooltip("A Perfect on a hit that is not the last of the combo drops the rest of the combo. " +
                 "Ordinary enemies: true. Boss (later): false, it carries on after the flinch.")]
        [SerializeField] private bool perfectCutsCombo;

        [Tooltip("Stagger after a Perfect on a hit that is not the last of the combo (s). Ordinary enemies 1.0; boss 0.5.")]
        [SerializeField, Min(0f)] private float midComboStaggerSeconds;

        [Tooltip("Stagger after a Perfect on the last hit (a single attack counts as the last hit) (s). GDD 2.5: 1.0.")]
        [SerializeField, Min(0f)] private float lastHitStaggerSeconds;

        [Tooltip("\"Hở\" after a Partial or a successful dodge of the last hit (s). GDD 2.5: 0.6.")]
        [SerializeField, Min(0f)] private float openingSeconds;

        /// <summary>Creates settings.</summary>
        public DamageWindowSettings(bool perfectCutsCombo, float midComboStaggerSeconds, float lastHitStaggerSeconds,
            float openingSeconds)
        {
            this.perfectCutsCombo = perfectCutsCombo;
            this.midComboStaggerSeconds = midComboStaggerSeconds;
            this.lastHitStaggerSeconds = lastHitStaggerSeconds;
            this.openingSeconds = openingSeconds;
        }

        /// <summary>GDD 2.5 values for ordinary enemies.</summary>
        public static DamageWindowSettings GddDefault => new DamageWindowSettings(true, 1.0f, 1.0f, 0.6f);

        /// <summary>True when a mid-combo Perfect drops the rest of the combo.</summary>
        public bool PerfectCutsCombo => perfectCutsCombo;
        /// <summary>Stagger after a mid-combo Perfect (s).</summary>
        public float MidComboStaggerSeconds => midComboStaggerSeconds;
        /// <summary>Stagger after a Perfect on the last hit (s).</summary>
        public float LastHitStaggerSeconds => lastHitStaggerSeconds;
        /// <summary>Opening after a Partial / dodge of the last hit (s).</summary>
        public float OpeningSeconds => openingSeconds;
    }

    /// <summary>
    /// One enemy type's health and damage windows (GDD 2.5, 5.6).
    /// Assets: Assets/_Project/Data/Enemies/Enemy_*.asset.
    /// </summary>
    [CreateAssetMenu(menuName = "Sightless/Enemies/Enemy Combat Profile", fileName = "Enemy_")]
    public sealed class EnemyCombatProfile : ScriptableObject
    {
        [Tooltip("Health. GDD 5.6: Saber Bandit 40, Spearman 50, Dart Thrower 25.")]
        [SerializeField, Min(1)] private int maxHealth = 40;

        [SerializeField] private DamageWindowSettings windows = DamageWindowSettings.GddDefault;

        /// <summary>Health.</summary>
        public int MaxHealth => maxHealth;

        /// <summary>Damage windows.</summary>
        public DamageWindowSettings Windows => windows;
    }
}
