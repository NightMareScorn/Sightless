using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Sightless.UI;
using Sightless.UI.Menu;
using Sightless.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sightless.Tests.Flow
{
    /// <summary>DEV-17: the scenes of the build and the way from one to the next.</summary>
    public sealed class SceneFlowTests
    {
        private const string DIR = "Assets/_Project/Scenes/";

        [TearDown]
        public void TearDown() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        private static T[] Open<T>(string scene) where T : Component =>
            EditorSceneManager.OpenScene($"{DIR}{scene}.unity", OpenSceneMode.Single).GetRootGameObjects()
                .SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();

        [Test]
        public void BuildList_IsBootstrapPrologueArea1MainMenuEnding()
        {
            CollectionAssert.AreEqual(new[] { "Bootstrap", "Prologue", "Area1", "MainMenu", "Ending" }.Select(n => $"{DIR}{n}.unity"),
                EditorBuildSettings.scenes.Select(s => s.path));
            Assert.IsTrue(EditorBuildSettings.scenes.All(s => s.enabled));
        }

        // Every serialized string of a Sightless component whose name ends in "Scene" is a scene it loads.
        [TestCase("Bootstrap", "MainMenu")]
        [TestCase("MainMenu", "Prologue")]
        [TestCase("Prologue", "Area1")]
        [TestCase("Area1", "Ending")]
        [TestCase("Ending", "MainMenu")]
        public void EverySceneNamedInALoader_IsEnabledInTheBuild(string scene, string next)
        {
            var named = new List<string>();
            foreach (MonoBehaviour mb in Open<MonoBehaviour>(scene))
            {
                if (mb == null || mb.GetType().Namespace?.StartsWith("Sightless") != true) continue;
                SerializedProperty p = new SerializedObject(mb).GetIterator();
                for (bool enter = true; p.NextVisible(enter); enter = false)
                    if (p.propertyType == SerializedPropertyType.String && p.name.EndsWith("Scene")) named.Add(p.stringValue);
            }

            CollectionAssert.AreEqual(new[] { next }, named);
            string[] enabled = EditorBuildSettings.scenes.Where(s => s.enabled)
                .Select(s => System.IO.Path.GetFileNameWithoutExtension(s.path)).ToArray();
            CollectionAssert.Contains(enabled, next);
            CollectionAssert.Contains(enabled, MainMenuScreen.SCENE, "the pause menu loads it");
        }

        [Test]
        public void MainMenu_HasTheArea1Background_BehindAStillCamera()
        {
            Assert.AreEqual(1, Open<MainMenuScreen>("MainMenu").Length);
            Assert.AreEqual(1, Object.FindObjectsByType<ParallaxBackground>().Length);
            Camera camera = Object.FindObjectsByType<Camera>().Single();
            CollectionAssert.IsEmpty(camera.GetComponents<MonoBehaviour>().Where(m => m.GetType().Name == "CinemachineBrain"));
            Assert.IsNotNull(camera.GetComponent<AudioListener>());
        }

        [Test]
        public void Ending_HasTheFluteAndTheCredits()
        {
            var so = new SerializedObject(Open<EndingScreen>("Ending").Single());
            Assert.AreEqual("sfx_prologue_flute", so.FindProperty("flute").objectReferenceValue.name);
            var credits = (TextAsset)so.FindProperty("credits").objectReferenceValue;
            List<CreditsLine> lines = CreditsRoll.Parse(credits.text);
            CollectionAssert.AreEqual(new[] { "SIGHTLESS", "Sound" }, lines.Where(l => l.IsHeading).Select(l => l.Text));
            Assert.AreEqual("Thank you for playing.", lines.Last().Text);

            var mainMenu = new SerializedObject(Open<MainMenuScreen>("MainMenu").Single());
            Assert.AreEqual(credits, mainMenu.FindProperty("credits").objectReferenceValue);
        }

        [TestCase("Ending", false)]
        [TestCase("", true)]
        public void Gatekeeper_WhenTheDeathFadeIsBlack_LoadsTheNextScene_OrWaitsForR(string next, bool waits)
        {
            GatekeeperEncounter encounter = Open<GatekeeperEncounter>("Area1").Single();
            var so = new SerializedObject(encounter);
            so.FindProperty("nextScene").stringValue = next;
            so.ApplyModifiedPropertiesWithoutUndo();
            var message = (UnityEngine.UI.Text)so.FindProperty("message").objectReferenceValue;
            message.enabled = false;
            var loaded = new List<string>();
            encounter.LoadScene = loaded.Add;

            GatekeeperEncounterTimeline t = encounter.Timeline;
            double now = 10.0;
            t.Enter(now);
            t.Tick(now += t.FadeOut);
            t.Tick(now += t.FadeIn);
            Assert.IsTrue(t.BossDied(now));
            encounter.Step(now += t.DeathHold);
            encounter.Step(now + t.DeathFade - 0.01);
            Assert.IsEmpty(loaded, "not black yet");
            encounter.Step(now += t.DeathFade);
            encounter.Step(now + 1.0);

            CollectionAssert.AreEqual(waits ? new string[0] : new[] { next }, loaded);
            Assert.AreEqual(waits, encounter.IsWaitingForRestart);
            Assert.AreEqual(waits, message.enabled);
            Assert.AreEqual(1f, t.Darkness(now + 1.0));
        }
    }
}
