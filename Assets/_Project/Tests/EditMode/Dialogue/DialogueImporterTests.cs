using System.Linq;
using NUnit.Framework;
using Sightless.Combat;
using Sightless.Dialogue;
using Sightless.EditorTools;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.Dialogue
{
    /// <summary>
    /// DEV-06 spec A: the importer can run twice without making duplicates and keeps tuned speaker values; the committed
    /// database holds the 78 lines, looked up by id, with the speakers of the spec (Elder × 0.8, Master × 1.0, System no
    /// blip).
    /// </summary>
    public class DialogueImporterTests
    {
        private const string TEMP = "Assets/_DialogueImporterTestTemp";
        private const string CSV = TEMP + "/table.csv";
        private const string DB = TEMP + "/Db.asset";
        private const string SPEAKERS = TEMP + "/Speakers";
        private const string CONFIG = TEMP + "/Config/DialogueConfig.asset";

        [SetUp]
        public void SetUp()
        {
            AssetDatabase.DeleteAsset(TEMP);
            AssetDatabase.CreateFolder("Assets", "_DialogueImporterTestTemp");
            Assert.IsTrue(AssetDatabase.CopyAsset(DialogueImporter.CSV_PATH, CSV));
        }

        [TearDown]
        public void TearDown() => AssetDatabase.DeleteAsset(TEMP);

        private static int AssetCount<T>(string folder) =>
            AssetDatabase.FindAssets($"t:{typeof(T).Name}", new[] { folder }).Length;

        [Test]
        public void ImportTwice_OneDatabaseWithEveryLineOnce()
        {
            DialogueImportResult first = DialogueImporter.Import(CSV, DB, SPEAKERS, CONFIG);
            DialogueImportResult second = DialogueImporter.Import(CSV, DB, SPEAKERS, CONFIG);

            Assert.IsTrue(first.Succeeded && second.Succeeded, string.Join("\n", second.Errors));
            Assert.AreSame(first.Database, second.Database);
            Assert.AreEqual(1, AssetCount<DialogueDatabase>(TEMP));
            Assert.AreEqual(4, AssetCount<DialogueSpeaker>(TEMP), "Elder, Master, System, Disciple");
            Assert.AreEqual(1, AssetCount<DialogueConfig>(TEMP));
            var db = AssetDatabase.LoadAssetAtPath<DialogueDatabase>(DB);
            Assert.AreEqual(78, db.Lines.Count);
            Assert.AreEqual(78, db.Lines.Select(l => l.Id).Distinct().Count());
            Assert.AreEqual(3, db.Vocabulary.Weapons.Count);
        }

        [Test]
        public void Reimport_KeepsTunedSpeakerValues()
        {
            DialogueImporter.Import(CSV, DB, SPEAKERS, CONFIG);
            var elder = AssetDatabase.LoadAssetAtPath<DialogueSpeaker>(SPEAKERS + "/Speaker_Elder.asset");
            elder.Configure(DialogueSpeakerId.Elder, "Old Elder", elder.BlipClips, 0.7f, 0.5f);
            EditorUtility.SetDirty(elder);

            DialogueImporter.Import(CSV, DB, SPEAKERS, CONFIG);

            elder = AssetDatabase.LoadAssetAtPath<DialogueSpeaker>(SPEAKERS + "/Speaker_Elder.asset");
            Assert.AreEqual("Old Elder", elder.DisplayName);
            Assert.AreEqual(0.7f, elder.BasePitch, 1e-6f);
        }

        [Test]
        public void BrokenTable_WritesNothingAndReportsLine()
        {
            System.IO.File.AppendAllText(CSV, "X-01,NOBODY,TALK,Hi,no,,,,\n");
            AssetDatabase.ImportAsset(CSV);
            UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("line 80"));

            DialogueImportResult r = DialogueImporter.Import(CSV, DB, SPEAKERS, CONFIG);

            Assert.IsFalse(r.Succeeded);
            Assert.IsNull(AssetDatabase.LoadAssetAtPath<DialogueDatabase>(DB));
        }

        [Test]
        public void CommittedDatabase_HasEveryLineById()
        {
            var db = AssetDatabase.LoadAssetAtPath<DialogueDatabase>(DialogueImporter.DATABASE_PATH);
            Assert.IsNotNull(db, DialogueImporter.DATABASE_PATH);
            Assert.AreEqual(78, db.Lines.Count);
            Assert.IsTrue(db.TryGet("P2-03", out DialogueLine saber));
            Assert.AreEqual("Saber!", saber.Text);
            Assert.AreEqual(DialogueMode.Call, saber.Mode);
            Assert.IsFalse(db.TryGet("Z9-99", out _));
        }

        [Test]
        public void CommittedDatabase_SpeakersMatchSpec()
        {
            var db = AssetDatabase.LoadAssetAtPath<DialogueDatabase>(DialogueImporter.DATABASE_PATH);
            DialogueSpeaker elder = db.Speaker(DialogueSpeakerId.Elder);
            DialogueSpeaker master = db.Speaker(DialogueSpeakerId.Master);
            DialogueSpeaker system = db.Speaker(DialogueSpeakerId.System);

            Assert.AreEqual("Elder", elder.DisplayName);
            Assert.AreEqual(0.8f, elder.BasePitch, 1e-6f);
            Assert.AreEqual("Master", master.DisplayName);
            Assert.AreEqual(1.0f, master.BasePitch, 1e-6f);
            CollectionAssert.AreEqual(new[] { "sfx_blip_master_a", "sfx_blip_master_b" },
                elder.BlipClips.Select(c => c.name).ToArray());
            CollectionAssert.AreEqual(elder.BlipClips.ToArray(), master.BlipClips.ToArray());
            Assert.AreEqual(string.Empty, system.DisplayName);
            Assert.IsFalse(system.HasBlips);
        }

        [Test]
        public void CommittedDatabase_VocabularyFillsCue()
        {
            var db = AssetDatabase.LoadAssetAtPath<DialogueDatabase>(DialogueImporter.DATABASE_PATH);
            var values = DialogueVariables.ForAttack("Spear", CombatSide.Right, 2, db.Vocabulary);
            Assert.AreEqual("Spear", values[DialogueVariables.WEAPON]);
            Assert.AreEqual("two thrusts", values[DialogueVariables.HITS]);
            Assert.AreEqual("spinning spear", values[DialogueVariables.CUE]);
            Assert.AreEqual("right", values[DialogueVariables.SIDE]);
        }

        [Test]
        public void CommittedConfig_HasSpecValues()
        {
            var config = AssetDatabase.LoadAssetAtPath<DialogueConfig>(DialogueImporter.CONFIG_PATH);
            Assert.IsNotNull(config);
            DialogueSettings s = config.Settings;
            Assert.AreEqual(40f, s.charactersPerSecond);
            Assert.AreEqual(2, s.charactersPerBlip);
            Assert.AreEqual(0.05f, s.blipPitchVariation, 1e-6f);
            Assert.AreEqual(1.0f, s.skipHoldSeconds, 1e-6f);
            Assert.AreEqual(1.2f, s.teachAdvanceSeconds, 1e-6f);
            Assert.AreEqual(1.0f, s.callSeconds, 1e-6f);
            Assert.AreEqual(2.5f, s.talkAutoCloseSeconds, 1e-6f);
            Assert.AreEqual(0.2f, config.TextSoundsVolume, 1e-6f, "set by ear 10/12");
        }
    }
}
