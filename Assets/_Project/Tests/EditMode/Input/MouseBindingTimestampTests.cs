using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Sightless.Core.Timing;
using Sightless.Input;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Sightless.Tests.Input
{
    /// <summary>
    /// DEV-04 KB+M (GD-06): mouse buttons, Shift and F are extra bindings of the existing
    /// actions, so a click reaches <see cref="InputReader"/> on the same path as a key and is
    /// stamped with the Input System event time mapped through <see cref="DspGameClock"/>.
    /// Uses the real SightlessControls asset and virtual devices fed with timed state events.
    /// </summary>
    public class MouseBindingTimestampTests
    {
        private const string ASSET_PATH = "Assets/_Project/Input/SightlessControls.inputactions";
        private const double TIME_TOLERANCE = 1e-9;
        // InputFeatureNames.kRunPlayerUpdatesInEditMode (internal in Input System 1.20).
        private const string RUN_PLAYER_UPDATES_IN_EDIT_MODE = "RUN_PLAYER_UPDATES_IN_EDIT_MODE";

        private Mouse _mouse;
        private Keyboard _keyboard;
        private InputActionAsset _asset;
        private GameObject _go;
        private InputReader _reader;
        private DspGameClock _clock;

        [SetUp]
        public void SetUp()
        {
            // Outside play mode the Input System only runs editor updates, which never trigger
            // actions. This flag makes it process player updates too; reset in TearDown.
            InputSystem.settings.SetInternalFeatureFlag(RUN_PLAYER_UPDATES_IN_EDIT_MODE, true);
            _mouse = InputSystem.AddDevice<Mouse>("TestMouse");
            _keyboard = InputSystem.AddDevice<Keyboard>("TestKeyboard");

            var source = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ASSET_PATH);
            Assert.IsNotNull(source, $"Missing {ASSET_PATH}");
            _asset = Object.Instantiate(source);
            // Only the test devices, so a real keyboard or mouse cannot fire during the test.
            _asset.devices = new InputDevice[] { _mouse, _keyboard };

            _go = new GameObject("InputReaderTest");
            _clock = _go.AddComponent<DspGameClock>();
            _reader = _go.AddComponent<InputReader>();
            var so = new SerializedObject(_reader);
            so.FindProperty("actions").objectReferenceValue = _asset;
            so.FindProperty("clock").objectReferenceValue = _clock;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Edit mode does not run Awake/OnEnable for plain MonoBehaviours.
            Invoke(_reader, "Awake");
            Invoke(_reader, "OnEnable");
        }

        [TearDown]
        public void TearDown()
        {
            if (_reader != null) Invoke(_reader, "OnDisable");
            if (_go != null) Object.DestroyImmediate(_go);
            if (_asset != null) Object.DestroyImmediate(_asset);
            if (_mouse != null) InputSystem.RemoveDevice(_mouse);
            if (_keyboard != null) InputSystem.RemoveDevice(_keyboard);
            InputSystem.settings.SetInternalFeatureFlag(RUN_PLAYER_UPDATES_IN_EDIT_MODE, false);
        }

        [Test]
        public void RightClick_RaisesParry_WithEventTimeMappedToDsp()
        {
            var presses = Record(h => _reader.ParryPressed += h);
            double t = InputState.currentTime + 0.5;

            ClickMouse(MouseButton.Right, t);

            Assert.AreEqual(1, presses.Count);
            Assert.AreEqual(_clock.InputTimeToDsp(t), presses[0], TIME_TOLERANCE);
        }

        [Test]
        public void LeftClick_RaisesStrike_WithEventTimeMappedToDsp()
        {
            var presses = Record(h => _reader.StrikePressed += h);
            double t = InputState.currentTime + 0.5;

            ClickMouse(MouseButton.Left, t);

            Assert.AreEqual(1, presses.Count);
            Assert.AreEqual(_clock.InputTimeToDsp(t), presses[0], TIME_TOLERANCE);
        }

        [Test]
        public void RightClickAndK_AreStampedOnTheSameTimeline()
        {
            var presses = Record(h => _reader.ParryPressed += h);
            double tMouse = InputState.currentTime + 0.5;
            double tKey = tMouse + 0.25;

            ClickMouse(MouseButton.Right, tMouse);
            TapKey(Key.K, tKey);

            Assert.AreEqual(2, presses.Count);
            Assert.AreEqual(0.25, presses[1] - presses[0], TIME_TOLERANCE);
        }

        [Test]
        public void LeftShift_RaisesDodge()
        {
            var presses = Record(h => _reader.DodgePressed += h);
            double t = InputState.currentTime + 0.5;

            TapKey(Key.LeftShift, t);

            Assert.AreEqual(1, presses.Count);
            Assert.AreEqual(_clock.InputTimeToDsp(t), presses[0], TIME_TOLERANCE);
        }

        [Test]
        public void F_RaisesTap()
        {
            var presses = Record(h => _reader.TapPressed += h);
            double t = InputState.currentTime + 0.5;

            TapKey(Key.F, t);

            Assert.AreEqual(1, presses.Count);
            Assert.AreEqual(_clock.InputTimeToDsp(t), presses[0], TIME_TOLERANCE);
        }

        [TestCase("Strike", "<Keyboard>/j")]
        [TestCase("Parry", "<Keyboard>/k")]
        [TestCase("Dodge", "<Keyboard>/l")]
        [TestCase("Tap", "<Keyboard>/i")]
        [TestCase("Strike", "<Mouse>/leftButton")]
        [TestCase("Parry", "<Mouse>/rightButton")]
        [TestCase("Dodge", "<Keyboard>/leftShift")]
        [TestCase("Tap", "<Keyboard>/f")]
        public void Asset_KeepsLayoutA_AndAddsKbmBindings(string action, string path)
        {
            InputAction a = _asset.FindActionMap(InputActionNames.GAMEPLAY_MAP).FindAction(action);
            bool found = false;
            foreach (InputBinding b in a.bindings)
                if (b.path == path) found = true;
            Assert.IsTrue(found, $"{action} has no binding {path}");
        }

        private static List<double> Record(System.Action<System.Action<double>> subscribe)
        {
            var list = new List<double>();
            subscribe(list.Add);
            return list;
        }

        private void ClickMouse(MouseButton button, double time)
        {
            InputSystem.QueueStateEvent(_mouse, new MouseState().WithButton(button), time);
            InputSystem.QueueStateEvent(_mouse, new MouseState(), time + 0.05);
            InputSystem.Update();
        }

        private void TapKey(Key key, double time)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key), time);
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(), time + 0.05);
            InputSystem.Update();
        }

        private static void Invoke(object target, string method)
        {
            target.GetType()
                .GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(target, null);
        }
    }

    /// <summary>GD-06 KB+M: cursor hidden and locked only while playing with focus.</summary>
    public class CursorPolicyTests
    {
        [Test] public void Playing_WithFocus_Locks() => Assert.IsTrue(CursorPolicy.ShouldLock(paused: false, hasFocus: true));
        [Test] public void Paused_Unlocks() => Assert.IsFalse(CursorPolicy.ShouldLock(paused: true, hasFocus: true));
        [Test] public void FocusLost_Unlocks() => Assert.IsFalse(CursorPolicy.ShouldLock(paused: false, hasFocus: false));
    }
}
