using System;
using System.Collections.Generic;
using System.Text;
using Sightless.Combat;
using UnityEngine;

namespace Sightless.Dialogue
{
    /// <summary>
    /// The words the variables of a line are made of (DEV-06 spec A): per weapon its <c>{weapon}</c> name and its
    /// <c>{cue}</c> phrase, and the <c>{side}</c> words. Kept in the <c>DialogueDatabase</c> asset, so no text is in
    /// code. Weapons are matched by the response that answers them (Parry = Saber, Dodge = Spear, Strike = Darts), never by
    /// name.
    /// </summary>
    [Serializable]
    public sealed class DialogueVocabulary
    {
        /// <summary>One weapon's words.</summary>
        [Serializable]
        public struct WeaponWords
        {
            /// <summary>The response that answers this weapon.</summary>
            public CombatResponse response;
            /// <summary><c>{weapon}</c>, e.g. "Saber".</summary>
            public string weapon;
            /// <summary><c>{cue}</c>, e.g. "blade leaving the sheath".</summary>
            public string cue;
        }

        [SerializeField] private List<WeaponWords> weapons = new List<WeaponWords>();
        [SerializeField] private string left = string.Empty;
        [SerializeField] private string right = string.Empty;

        /// <summary>Per-weapon words.</summary>
        public List<WeaponWords> Weapons => weapons;
        /// <summary><c>{side}</c> for an attack from the left.</summary>
        public string Left { get => left; set => left = value ?? string.Empty; }
        /// <summary><c>{side}</c> for an attack from the right.</summary>
        public string Right { get => right; set => right = value ?? string.Empty; }

        /// <summary>The words for the weapon answered by <paramref name="response"/>; false when there are none.</summary>
        public bool TryGetWeapon(CombatResponse response, out WeaponWords words)
        {
            foreach (WeaponWords w in weapons)
            {
                if (w.response != response) continue;
                words = w;
                return true;
            }
            words = default;
            return false;
        }

        /// <summary>The <c>{side}</c> word for <paramref name="side"/>.</summary>
        public string SideWord(CombatSide side) => side == CombatSide.Left ? left : right;
    }

    /// <summary>
    /// Fills <c>{name}</c> variables in a line (DEV-06 spec A). Pure. A variable the caller did not give stays in the text
    /// as <c>{name}</c> and is reported, never thrown; <see cref="FillOrReport"/> logs it as an error.
    /// </summary>
    public static class DialogueVariables
    {
        /// <summary>The weapon's name.</summary>
        public const string WEAPON = "weapon";
        /// <summary>Left / right of the player.</summary>
        public const string SIDE = "side";
        /// <summary>The weapon's sound, in words.</summary>
        public const string CUE = "cue";

        /// <summary>
        /// <paramref name="template"/> with every <c>{name}</c> found in <paramref name="values"/> replaced. Names not in
        /// it (or a null dictionary) are kept as written and listed in <paramref name="missing"/> (each once, in order).
        /// A '{' without a closing '}' is plain text.
        /// </summary>
        public static string Fill(string template, IReadOnlyDictionary<string, string> values, out List<string> missing)
        {
            missing = new List<string>();
            if (string.IsNullOrEmpty(template) || template.IndexOf('{') < 0) return template ?? string.Empty;
            var sb = new StringBuilder(template.Length + 16);
            int i = 0;
            while (i < template.Length)
            {
                char c = template[i];
                int close = c == '{' ? template.IndexOf('}', i + 1) : -1;
                if (close < 0)
                {
                    sb.Append(c);
                    i++;
                    continue;
                }
                string name = template.Substring(i + 1, close - i - 1);
                if (values != null && values.TryGetValue(name, out string value) && value != null) sb.Append(value);
                else
                {
                    sb.Append(template, i, close - i + 1);
                    if (!missing.Contains(name)) missing.Add(name);
                }
                i = close + 1;
            }
            return sb.ToString();
        }

        /// <summary>
        /// <see cref="Fill"/>, logging one error naming the line and the missing variables when any is missing. The text
        /// keeps the missing <c>{name}</c> so it is visible in game.
        /// </summary>
        public static string FillOrReport(string lineId, string template, IReadOnlyDictionary<string, string> values,
            UnityEngine.Object context = null)
        {
            string text = Fill(template, values, out List<string> missing);
            if (missing.Count > 0)
                Debug.LogError($"[Dialogue] {lineId}: no value for {{{string.Join("}, {", missing)}}}; shown as written.",
                    context);
            return text;
        }

        /// <summary>
        /// The variables for an attack: <c>{weapon}</c> and <c>{cue}</c> of the weapon answered by
        /// <paramref name="response"/>, <c>{side}</c> for <paramref name="side"/>. A weapon without words is left out (and
        /// reported when a line needs it).
        /// </summary>
        public static Dictionary<string, string> ForAttack(CombatResponse response, CombatSide side,
            DialogueVocabulary vocabulary)
        {
            var values = new Dictionary<string, string>();
            if (vocabulary == null) return values;
            if (vocabulary.TryGetWeapon(response, out DialogueVocabulary.WeaponWords w))
            {
                if (!string.IsNullOrEmpty(w.weapon)) values[WEAPON] = w.weapon;
                if (!string.IsNullOrEmpty(w.cue)) values[CUE] = w.cue;
            }
            string sideWord = vocabulary.SideWord(side);
            if (!string.IsNullOrEmpty(sideWord)) values[SIDE] = sideWord;
            return values;
        }
    }
}
