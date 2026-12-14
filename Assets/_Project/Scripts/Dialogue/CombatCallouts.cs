using System;
using System.Collections.Generic;
using Sightless.Combat;
using UnityEngine;

namespace Sightless.Dialogue
{
    /// <summary>
    /// The Elder's weapon CALLs (GDD 5.2; DEV-06 spec D): after every Tell 1 (<see cref="CombatDirector.Tell1Started"/>,
    /// raised when it sounds) the CALL for that weapon plays, before Tell 2. Weapons are matched by the attack's name
    /// (Saber → P2-03 "Saber!", Spear → P4-03, Darts → P5-03; ids in data): since DEV-28 all three are answered by Parry,
    /// so the response cannot tell them apart. Switch the component
    /// on or off to start or stop the calls (the sandbox's "Elder mode"; the Prologue later).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatCallouts : MonoBehaviour
    {
        /// <summary>One weapon's CALL.</summary>
        [Serializable]
        public struct Callout
        {
            /// <summary>The attack (its <see cref="AttackSpec.Name"/>, e.g. "Spear").</summary>
            public string attackName;
            /// <summary>The dialogue id of its CALL.</summary>
            public string lineId;
        }

        [SerializeField] private CombatDirector combat;
        [SerializeField] private DialogueRunner runner;
        [SerializeField] private List<Callout> callouts = new List<Callout>
        {
            new Callout { attackName = "Saber", lineId = "P2-03" },
            new Callout { attackName = "Spear", lineId = "P4-03" },
            new Callout { attackName = "Darts", lineId = "P5-03" },
        };

        /// <summary>The last Tell 1 called out (readout).</summary>
        public Tell1Info? LastTell1 { get; private set; }
        /// <summary>The id of the last CALL played.</summary>
        public string LastLineId { get; private set; }

        /// <summary>The CALL id for the attack named <paramref name="attackName"/>, or null.</summary>
        public string IdFor(string attackName)
        {
            if (string.IsNullOrEmpty(attackName)) return null;
            foreach (Callout c in callouts)
                if (c.attackName == attackName && !string.IsNullOrEmpty(c.lineId)) return c.lineId;
            return null;
        }

        private void OnEnable()
        {
            if (combat != null) combat.Tell1Started += OnTell1;
        }

        private void OnDisable()
        {
            if (combat != null) combat.Tell1Started -= OnTell1;
        }

        /// <summary>Plays the CALL for <paramref name="info"/> (Tell1Started; tests call it directly).</summary>
        public void OnTell1(Tell1Info info)
        {
            string id = IdFor(info.Spec.Name);
            if (id == null || runner == null) return;
            LastTell1 = info;
            LastLineId = id;
            Dictionary<string, string> values = runner.Database != null
                ? DialogueVariables.ForAttack(info.Spec.Name, info.Side, 1, runner.Database.Vocabulary)
                : null;
            runner.PlayCall(id, values);
        }
    }
}
