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
    /// DEV-06 Q3 and spec E on the real SightlessControls asset: Enter and numpad Enter are Interact; every keyboard / mouse
    /// binding of Strike / Parry / Dodge / Tap belongs to exactly one layout; icon labels come from the bindings (Parry:
    /// "RMB" / "K", Jump: "Space" in both); and the reader tells which layout a press came from and whether E is held.
    /// </summary>
    public class InputBindingTests
    {
        private const string ASSET_PATH = "Assets/_Project/Input/SightlessControls.inputactions";

        private InputActionAsset _asset;
        private InputActionMap _map;

        [SetUp]
        public void SetUp()
        {
            var source = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ASSET_PATH);
            Assert.IsNotNull(source, ASSET_PATH);
            _asset = Object.Instantiate(source);
            _map = _asset.FindActionMap(InputActionNames.GAMEPLAY_MAP, true);
        }

        [TearDown]
        public void TearDown()
        {
            if (_asset != null) Object.DestroyImmediate(_asset);
        }

        private InputAction Action(string name) => _map.FindAction(name, true);

        [TestCase("<Keyboard>/e")]
        [TestCase("<Keyboard>/enter")]
        [TestCase("<Keyboard>/numpadEnter")]
        public void Interact_HasKey(string path)
        {
            bool found = false;
            foreach (InputBinding b in Action(InputActionNames.INTERACT).bindings)
                if (b.path == path && b.groups.Contains(KeyLayouts.KEYBOARD_GROUP)) found = true;
            Assert.IsTrue(found, path);
        }

        [TestCase("Strike")]
        [TestCase("Parry")]
        [TestCase("Dodge")]
        [TestCase("Tap")]
        public void CombatKeys_EachKeyboardBindingHasExactlyOneLayout(string action)
        {
            int mouse = 0, jkl = 0;
            foreach (InputBinding b in Action(action).bindings)
            {
                if (!b.groups.Contains(KeyLayouts.KEYBOARD_GROUP)) continue;
                KeyLayout? layout = KeyLayouts.LayoutOf(b);
                Assert.IsTrue(layout.HasValue, $"{action} {b.path} has no layout");
                Assert.IsFalse(b.groups.Contains(KeyLayouts.MOUSE_GROUP) && b.groups.Contains(KeyLayouts.JKL_GROUP));
                if (layout == KeyLayout.Mouse) mouse++;
                else jkl++;
            }
            Assert.AreEqual(1, mouse, action);
            Assert.AreEqual(1, jkl, action);
        }

        [TestCase("Jump")]
        [TestCase("Tea")]
        [TestCase("Interact")]
        public void SharedKeys_HaveNoLayout(string action)
        {
            foreach (InputBinding b in Action(action).bindings)
                Assert.IsNull(KeyLayouts.LayoutOf(b), $"{action} {b.path}");
        }

        [TestCase("Strike", KeyLayout.Mouse, "<Mouse>/leftButton")]
        [TestCase("Parry", KeyLayout.Mouse, "<Mouse>/rightButton")]
        [TestCase("Dodge", KeyLayout.Mouse, "<Keyboard>/leftShift")]
        [TestCase("Tap", KeyLayout.Mouse, "<Keyboard>/f")]
        [TestCase("Strike", KeyLayout.Jkl, "<Keyboard>/j")]
        [TestCase("Parry", KeyLayout.Jkl, "<Keyboard>/k")]
        [TestCase("Dodge", KeyLayout.Jkl, "<Keyboard>/l")]
        [TestCase("Tap", KeyLayout.Jkl, "<Keyboard>/i")]
        [TestCase("Jump", KeyLayout.Mouse, "<Keyboard>/space")]
        [TestCase("Jump", KeyLayout.Jkl, "<Keyboard>/space")]
        [TestCase("Tea", KeyLayout.Jkl, "<Keyboard>/q")]
        public void IconBinding_IsTheLayoutsKey(string action, KeyLayout layout, string path)
        {
            InputAction a = Action(action);
            int index = KeyLayouts.IconBindingIndex(a, layout);
            Assert.GreaterOrEqual(index, 0);
            Assert.AreEqual(path, a.bindings[index].path);
        }

        [Test]
        public void Label_Parry_RmbOrK()
        {
            Assert.AreEqual("RMB", KeyLayouts.Label(Action(InputActionNames.PARRY), KeyLayout.Mouse));
            Assert.AreEqual("K", KeyLayouts.Label(Action(InputActionNames.PARRY), KeyLayout.Jkl));
        }

        [Test]
        public void Label_Jump_SpaceInBoth()
        {
            Assert.AreEqual("Space", KeyLayouts.Label(Action(InputActionNames.JUMP), KeyLayout.Mouse));
            Assert.AreEqual("Space", KeyLayouts.Label(Action(InputActionNames.JUMP), KeyLayout.Jkl));
        }

        [Test]
        public void Label_FollowsARebinding()
        {
            InputAction parry = Action(InputActionNames.PARRY);
            int index = KeyLayouts.IconBindingIndex(parry, KeyLayout.Jkl);
            parry.ApplyBindingOverride(index, "<Keyboard>/p");
            Assert.AreEqual("P", KeyLayouts.Label(parry, KeyLayout.Jkl));
        }
    }

    /// <summary>DEV-06 spec E with virtual devices: the reader reports the layout of each combat press and E held.</summary>
    public class InputReaderLayoutTests
    {
        private const string ASSET_PATH = "Assets/_Project/Input/SightlessControls.inputactions";
        private const string RUN_PLAYER_UPDATES_IN_EDIT_MODE = "RUN_PLAYER_UPDATES_IN_EDIT_MODE";

        private Mouse _mouse;
        private Keyboard _keyboard;
        private InputActionAsset _asset;
        private GameObject _go;
        private InputReader _reader;
        private double _time;
        private readonly List<(string action, KeyLayout? layout)> _presses = new List<(string, KeyLayout?)>();

        [SetUp]
        public void SetUp()
        {
            InputSystem.settings.SetInternalFeatureFlag(RUN_PLAYER_UPDATES_IN_EDIT_MODE, true);
            _mouse = InputSystem.AddDevice<Mouse>("TestMouse");
            _keyboard = InputSystem.AddDevice<Keyboard>("TestKeyboard");
            _asset = Object.Instantiate(AssetDatabase.LoadAssetAtPath<InputActionAsset>(ASSET_PATH));
            _asset.devices = new InputDevice[] { _mouse, _keyboard };
            _go = new GameObject("InputReaderLayoutTest");
            var clock = _go.AddComponent<DspGameClock>();
            _reader = _go.AddComponent<InputReader>();
            var so = new SerializedObject(_reader);
            so.FindProperty("actions").objectReferenceValue = _asset;
            so.FindProperty("clock").objectReferenceValue = clock;
            so.FindProperty("lockCursorWhilePlaying").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            Invoke(_reader, "Awake");
            Invoke(_reader, "OnEnable");
            _presses.Clear();
            _time = InputState.currentTime + 0.5;
            _reader.LayoutKeyPressed += (a, l) => _presses.Add((a, l));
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
        public void KeyK_ReportsParryFromJkl()
        {
            TapKey(Key.K);
            CollectionAssert.AreEqual(new[] { (InputActionNames.PARRY, (KeyLayout?)KeyLayout.Jkl) }, _presses);
        }

        [Test]
        public void RightClick_ReportsParryFromMouse()
        {
            double t = NextTime();
            InputSystem.QueueStateEvent(_mouse, new MouseState().WithButton(MouseButton.Right), t);
            InputSystem.QueueStateEvent(_mouse, new MouseState(), t + 0.05);
            InputSystem.Update();
            CollectionAssert.AreEqual(new[] { (InputActionNames.PARRY, (KeyLayout?)KeyLayout.Mouse) }, _presses);
        }

        [Test]
        public void ShiftThenL_ReportsBothLayoutsInOrder()
        {
            TapKey(Key.LeftShift);
            TapKey(Key.L);
            CollectionAssert.AreEqual(new[]
            {
                (InputActionNames.DODGE, (KeyLayout?)KeyLayout.Mouse),
                (InputActionNames.DODGE, (KeyLayout?)KeyLayout.Jkl),
            }, _presses);
        }

        [Test]
        public void Enter_RaisesInteract()
        {
            int interact = 0;
            _reader.InteractPressed += () => interact++;
            TapKey(Key.Enter);
            TapKey(Key.NumpadEnter);
            Assert.AreEqual(2, interact);
        }

        [Test]
        public void InteractHeld_WhileEIsDown()
        {
            double t = NextTime();
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.E), t);
            InputSystem.Update();
            Assert.IsTrue(_reader.InteractHeld);
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(), t + 0.1);
            InputSystem.Update();
            Assert.IsFalse(_reader.InteractHeld);
        }

        private void TapKey(Key key)
        {
            double t = NextTime();
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key), t);
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(), t + 0.05);
            InputSystem.Update();
        }

        /// <summary>Event times must keep increasing across taps, or the later events are dropped as stale.</summary>
        private double NextTime() => _time += 0.5;

        private static void Invoke(object target, string method)
        {
            target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
        }
    }
}
