using System.Reflection;
using NUnit.Framework;
using Sightless.CameraRig;
using Sightless.Player;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.CameraRig
{
    /// <summary>
    /// LD-02 (plan Q1): walking into the next room slides the camera over roomBlendSeconds; without it, after a teleport and
    /// after <see cref="GameCamera.CutToPlayer"/> the camera cuts as before.
    /// </summary>
    public class CameraRoomSlideTests
    {
        private const float SECONDS = 0.35f;
        private const float EPS = 1e-4f;
        private const float PIXEL = 1f / 32f;

        private GameObject _player, _camera, _left, _right;
        private GameCamera _game;

        [SetUp]
        public void SetUp()
        {
            // Two rooms side by side, one view high: x 0..30 and 30..60.
            _player = new GameObject("Player");
            _player.AddComponent<Rigidbody2D>();
            PlayerMotor motor = _player.AddComponent<PlayerMotor>();
            // Edit mode runs no Awake: give the motor the model the camera reads.
            var model = new PlayerMovementModel(AssetDatabase.LoadAssetAtPath<PlayerMovementConfig>(
                "Assets/_Project/Data/Config/PlayerMovementConfig.asset"));
            model.ResetState(true);
            typeof(PlayerMotor).GetField("_model", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(motor, model);
            _left = MakeRoom(15f);
            _right = MakeRoom(45f);
            _camera = new GameObject("Camera");
            _game = _camera.AddComponent<GameCamera>();
            var so = new SerializedObject(_game);
            so.FindProperty("config").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<CameraConfig>("Assets/_Project/Data/Config/CameraConfig.asset");
            so.FindProperty("player").objectReferenceValue = motor;
            SerializedProperty rooms = so.FindProperty("rooms");
            rooms.arraySize = 2;
            rooms.GetArrayElementAtIndex(0).objectReferenceValue = _left.GetComponent<CameraRoom>();
            rooms.GetArrayElementAtIndex(1).objectReferenceValue = _right.GetComponent<CameraRoom>();
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in new[] { _camera, _player, _left, _right }) Object.DestroyImmediate(go);
        }

        [Test]
        public void Slide_EasesTheOffsetToZero_HalfwayAtHalfTime()
        {
            var s = new CameraRoomSlide();

            s.Begin(new Vector2(-10f, 4f), SECONDS);

            Assert.AreEqual(-10f, s.Step(0f).x, EPS);
            Assert.AreEqual(-5f, s.Step(SECONDS * 0.5f).x, EPS);
            Assert.AreEqual(Vector2.zero, s.Step(SECONDS * 0.5f + EPS));
            Assert.IsFalse(s.IsSliding);
        }

        [Test]
        public void Slide_OfNoTime_OrCancelled_HasNoOffset()
        {
            var s = new CameraRoomSlide();
            s.Begin(Vector2.one, 0f);
            Assert.AreEqual(Vector2.zero, s.Offset);

            s.Begin(Vector2.one, SECONDS);
            s.Cancel();
            Assert.AreEqual(Vector2.zero, s.Step(0.01f));
        }

        [Test]
        public void WalkingIntoTheNextRoom_WithABlend_StartsFromTheOldView()
        {
            float before = WalkAcross(SECONDS);

            Assert.AreEqual(20f, before, PIXEL, "held at the edge of the left room");
            // Edit mode may report a long frame: the view is somewhere on the way, never past the new room's edge.
            Assert.That(_camera.transform.position.x, Is.InRange(20f - PIXEL, 40f + PIXEL));
            Assert.IsTrue(Slide().IsSliding || Time.deltaTime >= SECONDS);
        }

        [Test]
        public void WalkingIntoTheNextRoom_WithoutABlend_Cuts()
        {
            WalkAcross(0f);

            Assert.AreEqual(40f, _camera.transform.position.x, PIXEL);
        }

        [Test]
        public void ATeleport_OrCutToPlayer_Cuts_EvenWithABlend()
        {
            SetBlend(SECONDS);
            Frame(5f);
            Frame(45f);
            Assert.AreEqual(45f, _camera.transform.position.x, PIXEL, "teleport");

            Frame(30.2f); // another jump, to just inside the right room
            _game.CutToPlayer();
            Frame(29.8f);
            Assert.AreEqual(20f, _camera.transform.position.x, PIXEL, "CutToPlayer");
            Assert.IsFalse(Slide().IsSliding);
        }

        private float WalkAcross(float blend)
        {
            SetBlend(blend);
            Frame(29.8f);
            float before = _camera.transform.position.x;
            Frame(30.2f);
            return before;
        }

        private void Frame(float x)
        {
            _player.transform.position = new Vector3(x, 0f, 0f);
            Call("LateUpdate");
        }

        private void SetBlend(float seconds)
        {
            var so = new SerializedObject(_game);
            so.FindProperty("roomBlendSeconds").floatValue = seconds;
            so.ApplyModifiedPropertiesWithoutUndo();
            Call("Awake");
            Call("OnEnable");
        }

        private CameraRoomSlide Slide() => (CameraRoomSlide)typeof(GameCamera)
            .GetField("_slide", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_game);

        private void Call(string method) => typeof(GameCamera)
            .GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_game, null);

        private static GameObject MakeRoom(float centreX)
        {
            var go = new GameObject("Room");
            go.transform.position = new Vector3(centreX, 1f, 0f);
            var so = new SerializedObject(go.AddComponent<CameraRoom>());
            so.FindProperty("size").vector2Value = new Vector2(30f, 11.25f);
            so.ApplyModifiedPropertiesWithoutUndo();
            return go;
        }
    }
}
