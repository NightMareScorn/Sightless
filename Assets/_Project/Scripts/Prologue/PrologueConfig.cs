using UnityEngine;

namespace Sightless.Prologue
{
    /// <summary>
    /// The Prologue's tuning asset (gameplay values are data, not code). Asset: Assets/_Project/Data/Config/PrologueConfig.asset.
    /// </summary>
    [CreateAssetMenu(menuName = "Sightless/Prologue Config", fileName = "PrologueConfig")]
    public sealed class PrologueConfig : ScriptableObject
    {
        [SerializeField] private PrologueSettings settings = PrologueSettings.Default;

        /// <summary>The values.</summary>
        public PrologueSettings Settings => settings;
    }
}
