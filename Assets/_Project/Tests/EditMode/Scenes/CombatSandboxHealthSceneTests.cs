using System.Linq;
using NUnit.Framework;
using Sightless.Audio;
using Sightless.CameraRig;
using Sightless.Combat;
using Sightless.Player;
using Sightless.UI;
using Sightless.World;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sightless.Tests.Scenes
{
    /// <summary>
    /// DEV-08 step 9: the combat sandbox carries the player's health (PlayerHealth, sensor, sounds, HUD, F5/F6/F7 keys), the
    /// GD-07 camera rig and two rooms, the second with one pit, one spikes strip, two SafeGround points and two assist zones.
    /// </summary>
    public class CombatSandboxHealthSceneTests
    {
        private const string SCENE = "Assets/_Project/Scenes/Sandbox/CombatSandbox.unity";

        [TearDown]
        public void TearDown()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        private static T[] All<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();

        [Test]
        public void Scene_HasThePlayersHealthParts()
        {
            Scene scene = EditorSceneManager.OpenScene(SCENE, OpenSceneMode.Single);

            Assert.AreEqual(1, All<PlayerHealth>(scene).Length, "PlayerHealth");
            Assert.AreEqual(1, All<PlayerHazardSensor>(scene).Length, "PlayerHazardSensor");
            Assert.AreEqual(1, All<PlayerVitalsAudio>(scene).Length, "PlayerVitalsAudio");
            Assert.AreEqual(1, All<HealthSandboxKeys>(scene).Length, "HealthSandboxKeys");
            Assert.AreEqual(1, All<HealthBarView>(scene).Length, "HealthBarView");
            Assert.AreEqual(1, All<TeaCounterView>(scene).Length, "TeaCounterView");
            // The HUD's scaler; DEV-06 adds a second one on the dialogue canvas.
            Assert.AreEqual(1, All<PixelCanvasScaler>(scene).Count(c => c.GetComponentInChildren<HealthBarView>(true) != null),
                "PixelCanvasScaler on the HUD");
            Assert.AreEqual(1, All<GameCamera>(scene).Length, "GameCamera");
        }

        [Test]
        public void Scene_HasTwoRooms_TheSecondWithTheHazards()
        {
            Scene scene = EditorSceneManager.OpenScene(SCENE, OpenSceneMode.Single);
            Room[] rooms = All<Room>(scene);

            Assert.AreEqual(2, rooms.Length);
            Room hazards = rooms.Single(r => r.GetComponentsInChildren<HazardZone>(true).Length > 0);
            HazardZone[] zones = hazards.GetComponentsInChildren<HazardZone>(true);
            Assert.AreEqual(1, zones.Count(z => z.Kind == HazardKind.Pit), "pits");
            Assert.AreEqual(1, zones.Count(z => z.Kind == HazardKind.Spikes), "spikes");
            Assert.AreEqual(2, hazards.GetComponentsInChildren<SafeGround>(true).Length, "SafeGround");
            Assert.AreEqual(2, hazards.GetComponentsInChildren<HazardAssistZone>(true).Length, "assist zones");
        }

        [Test]
        public void Readout_VitalsLine_ShowsHealthTeaAndState()
        {
            string line = CombatDebugReadout.VitalsLine(60, 100, 1, 2, "healing");

            Assert.AreEqual("Player  HP 60/100  Tea \u00d71/2  healing", line);
        }
    }
}
