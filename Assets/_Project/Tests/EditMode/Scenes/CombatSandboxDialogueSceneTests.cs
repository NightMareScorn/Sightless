using System.Linq;
using NUnit.Framework;
using Sightless.Combat;
using Sightless.Dialogue;
using Sightless.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sightless.Tests.Scenes
{
    /// <summary>
    /// DEV-06 step 8: the combat sandbox carries the dialogue (runner, view, blips, hints, weapon CALLs off until F8, keys)
    /// wired to the real database and config, a dialogue canvas over the HUD on the 640 × 360 integer scale, and the F1
    /// blackout canvas under both (Q10).
    /// </summary>
    public class CombatSandboxDialogueSceneTests
    {
        private const string SCENE = "Assets/_Project/Scenes/Sandbox/CombatSandbox.unity";

        [TearDown]
        public void TearDown()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        private static T[] All<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();

        private static Object Ref(Object target, string field) =>
            new SerializedObject(target).FindProperty(field).objectReferenceValue;

        [Test]
        public void Scene_HasTheDialogueParts()
        {
            Scene scene = EditorSceneManager.OpenScene(SCENE, OpenSceneMode.Single);

            Assert.AreEqual(1, All<DialogueRunner>(scene).Length, "DialogueRunner");
            Assert.AreEqual(1, All<DialogueView>(scene).Length, "DialogueView");
            Assert.AreEqual(1, All<TextBlipPlayer>(scene).Length, "TextBlipPlayer");
            Assert.AreEqual(1, All<DialogueHints>(scene).Length, "DialogueHints");
            Assert.AreEqual(1, All<CombatCallouts>(scene).Length, "CombatCallouts");
            Assert.AreEqual(1, All<DialogueSandboxKeys>(scene).Length, "DialogueSandboxKeys");
        }

        [Test]
        public void Runner_UsesTheCommittedDatabaseAndLocksThroughPlayerHealth()
        {
            Scene scene = EditorSceneManager.OpenScene(SCENE, OpenSceneMode.Single);
            DialogueRunner runner = All<DialogueRunner>(scene).Single();

            Assert.AreEqual("DialogueDatabase", Ref(runner, "database").name);
            Assert.AreEqual("DialogueConfig", Ref(runner, "config").name);
            Assert.IsNotNull(Ref(runner, "health"), "locks go through PlayerHealth");
            Assert.IsNotNull(Ref(runner, "blips"));
            Assert.IsNotNull(Ref(runner, "input"));
        }

        [Test]
        public void Callouts_OffUntilElderMode()
        {
            Scene scene = EditorSceneManager.OpenScene(SCENE, OpenSceneMode.Single);
            Assert.IsFalse(All<CombatCallouts>(scene).Single().enabled);
        }

        [Test]
        public void DialogueCanvas_PixelScaledAndOverTheHud()
        {
            Scene scene = EditorSceneManager.OpenScene(SCENE, OpenSceneMode.Single);
            DialogueView view = All<DialogueView>(scene).Single();
            Canvas canvas = view.GetComponent<Canvas>();
            GameObject hud = scene.GetRootGameObjects().Single(r => r.name == "HUD");

            Assert.IsNotNull(canvas);
            Assert.AreEqual(RenderMode.ScreenSpaceOverlay, canvas.renderMode);
            Assert.IsNotNull(view.GetComponent<PixelCanvasScaler>());
            Assert.Greater(canvas.sortingOrder, hud.GetComponent<Canvas>().sortingOrder);
            var box = (GameObject)Ref(view, "box");
            var rect = (RectTransform)box.transform;
            Assert.AreEqual(Vector2.zero, rect.anchorMin, "anchored at the bottom");
            Assert.AreEqual(new Vector2(624, 64), rect.sizeDelta);
        }

        [Test]
        public void Blackout_UnderTheHudAndTheDialogue_OffAtStart()
        {
            Scene scene = EditorSceneManager.OpenScene(SCENE, OpenSceneMode.Single);
            CombatDebugReadout readout = All<CombatDebugReadout>(scene).Single();
            var blackout = (GameObject)Ref(readout, "blackout");
            Canvas dialogue = All<DialogueView>(scene).Single().GetComponent<Canvas>();
            Canvas hud = scene.GetRootGameObjects().Single(r => r.name == "HUD").GetComponent<Canvas>();

            Assert.IsNotNull(blackout);
            Assert.IsFalse(blackout.activeSelf);
            Canvas black = blackout.GetComponent<Canvas>();
            Assert.Less(black.sortingOrder, hud.sortingOrder);
            Assert.Less(black.sortingOrder, dialogue.sortingOrder);
            Assert.IsNotNull(Ref(readout, "dialogueKeys"));
        }
    }
}
