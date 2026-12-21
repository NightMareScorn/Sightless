using System;
using System.Collections.Generic;
using System.IO;
using Sightless.Combat;
using Sightless.Dialogue;
using UnityEditor;
using UnityEngine;

namespace Sightless.EditorTools
{
    /// <summary>What one import did.</summary>
    public sealed class DialogueImportResult
    {
        /// <summary>Problems found in the table, with their lines. Non-empty: nothing was written.</summary>
        public readonly List<string> Errors = new List<string>();
        /// <summary>The database written (null when the import failed).</summary>
        public DialogueDatabase Database;
        /// <summary>Lines written.</summary>
        public int LineCount;
        /// <summary>True when nothing went wrong.</summary>
        public bool Succeeded => Errors.Count == 0 && Database != null;
    }

    /// <summary>
    /// Imports Assets/_Project/Data/Dialogue/dialogue_mvp.csv into the one <see cref="DialogueDatabase"/> asset (DEV-06
    /// spec A). Can be run again at any time: the asset is kept (references to it survive) and its lines replaced; the
    /// speaker assets and the <see cref="DialogueConfig"/> are created only when missing, so tuned values are never
    /// overwritten; the {weapon} / {cue} / {side} words are filled only when empty. A table with any error writes nothing
    /// and logs every error with its line.
    /// Menu: Sightless → Import Dialogue. Batchmode: <c>-executeMethod Sightless.EditorTools.DialogueImporter.ImportFromCommandLine</c>.
    /// </summary>
    public static class DialogueImporter
    {
        /// <summary>The table.</summary>
        public const string CSV_PATH = "Assets/_Project/Data/Dialogue/dialogue_mvp.csv";
        /// <summary>The database asset.</summary>
        public const string DATABASE_PATH = "Assets/_Project/Data/Dialogue/DialogueDatabase.asset";
        /// <summary>Folder of the speaker assets.</summary>
        public const string SPEAKERS_DIR = "Assets/_Project/Data/Dialogue/Speakers";
        /// <summary>The dialogue tuning asset.</summary>
        public const string CONFIG_PATH = "Assets/_Project/Data/Config/DialogueConfig.asset";
        private const string BLIP_A = "Assets/_Project/Audio/Blip/sfx_blip_master_a.wav";
        private const string BLIP_B = "Assets/_Project/Audio/Blip/sfx_blip_master_b.wav";

        // Authoring seeds for new assets only (spec A); the assets are the source of truth afterwards.
        private const float ELDER_PITCH = 0.8f; // GDD 3.6: the Master's blip 20 % lower
        private const float DISCIPLE_PITCH = 1.15f; // DEV-15: the Master's blip 15 % higher
        // DEV-28: matched by the attack's name; {hits} words per number of hits, from 1.
        private static readonly (string attackName, string weapon, string cue, string[] hits)[] WEAPON_SEEDS =
        {
            ("Saber", "Saber", "blade leaving the sheath", new[] { "one slash", "two slashes", "three slashes" }),
            ("Spear", "Spear", "spinning spear", new[] { "one thrust", "two thrusts" }),
            ("Darts", "Darts", "jingling darts", new[] { "one throw", "two throws", "three throws" }),
        };

        /// <summary>Imports the real table into the real assets.</summary>
        [MenuItem("Sightless/Import Dialogue")]
        public static void ImportMenu()
        {
            DialogueImportResult r = Import();
            if (r.Succeeded) Debug.Log($"[DialogueImporter] {r.LineCount} lines → {DATABASE_PATH}", r.Database);
        }

        /// <summary>Batchmode entry; exits 1 when the table has errors.</summary>
        public static void ImportFromCommandLine()
        {
            try
            {
                DialogueImportResult r = Import();
                EditorApplication.Exit(r.Succeeded ? 0 : 1);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>Imports the real table into the real assets.</summary>
        public static DialogueImportResult Import() => Import(CSV_PATH, DATABASE_PATH, SPEAKERS_DIR, CONFIG_PATH);

        /// <summary>
        /// Imports <paramref name="csvPath"/> into the database at <paramref name="databasePath"/> (created when missing),
        /// with speakers in <paramref name="speakersDir"/> and the config at <paramref name="configPath"/> (both created
        /// when missing, never overwritten). Paths are project-relative ("Assets/…").
        /// </summary>
        public static DialogueImportResult Import(string csvPath, string databasePath, string speakersDir, string configPath)
        {
            var result = new DialogueImportResult();
            if (!File.Exists(csvPath))
            {
                result.Errors.Add($"{csvPath} not found.");
                Report(result, csvPath);
                return result;
            }

            List<DialogueLine> lines = DialogueCsv.ParseLines(File.ReadAllText(csvPath), result.Errors);
            if (result.Errors.Count > 0)
            {
                Report(result, csvPath);
                return result;
            }

            var speakers = new List<DialogueSpeaker>
            {
                GetOrCreateSpeaker(speakersDir, DialogueSpeakerId.Elder, "Elder", ELDER_PITCH, true),
                GetOrCreateSpeaker(speakersDir, DialogueSpeakerId.Master, "Master", 1f, true),
                GetOrCreateSpeaker(speakersDir, DialogueSpeakerId.System, string.Empty, 1f, false),
                GetOrCreateSpeaker(speakersDir, DialogueSpeakerId.Disciple, "Disciple", DISCIPLE_PITCH, true),
            };
            GetOrCreate<DialogueConfig>(configPath);

            DialogueDatabase db = GetOrCreate<DialogueDatabase>(databasePath);
            db.SetLines(lines);
            db.SetSpeakers(speakers);
            SeedVocabulary(db.Vocabulary);
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();

            result.Database = db;
            result.LineCount = lines.Count;
            return result;
        }

        private static void Report(DialogueImportResult r, string csvPath)
        {
            foreach (string e in r.Errors) Debug.LogError($"[DialogueImporter] {csvPath}: {e}");
        }

        private static void SeedVocabulary(DialogueVocabulary v)
        {
            foreach ((string attackName, string weapon, string cue, string[] hits) in WEAPON_SEEDS)
            {
                if (v.TryGetWeapon(attackName, out _)) continue;
                // An entry from before DEV-28 (matched by response) has no attack name yet: complete it, keep its words.
                int old = v.Weapons.FindIndex(w => string.IsNullOrEmpty(w.attackName) && w.weapon == weapon);
                if (old >= 0)
                {
                    DialogueVocabulary.WeaponWords w = v.Weapons[old];
                    w.attackName = attackName;
                    if (w.hitsWords == null || w.hitsWords.Length == 0) w.hitsWords = (string[])hits.Clone();
                    v.Weapons[old] = w;
                }
                else
                    v.Weapons.Add(new DialogueVocabulary.WeaponWords
                        { attackName = attackName, weapon = weapon, cue = cue, hitsWords = (string[])hits.Clone() });
            }
            if (string.IsNullOrEmpty(v.Left)) v.Left = "left";
            if (string.IsNullOrEmpty(v.Right)) v.Right = "right";
        }

        private static DialogueSpeaker GetOrCreateSpeaker(string dir, DialogueSpeakerId id, string displayName, float pitch,
            bool blips)
        {
            string path = $"{dir}/Speaker_{id}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<DialogueSpeaker>(path);
            if (existing != null) return existing;
            EnsureFolder(dir);
            var s = ScriptableObject.CreateInstance<DialogueSpeaker>();
            var clips = new List<AudioClip>();
            if (blips)
            {
                foreach (string clipPath in new[] { BLIP_A, BLIP_B })
                {
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
                    if (clip != null) clips.Add(clip);
                    else Debug.LogWarning($"[DialogueImporter] blip {clipPath} missing.");
                }
            }
            s.Configure(id, displayName, clips, pitch, 1f);
            AssetDatabase.CreateAsset(s, path);
            return s;
        }

        private static T GetOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            EnsureFolder(Path.GetDirectoryName(path)?.Replace('\\', '/'));
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void EnsureFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder) || AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
