using UnityEngine.InputSystem;

namespace Sightless.Input
{
    /// <summary>
    /// The two keyboard layouts (GD-06, DEV-06 spec E). Each Strike / Parry / Dodge / Tap binding in
    /// SightlessControls.inputactions carries one of the binding groups <see cref="KeyLayouts.MOUSE_GROUP"/> or
    /// <see cref="KeyLayouts.JKL_GROUP"/>; Jump (Space) and Tea (Q) are shared and carry neither.
    /// </summary>
    public enum KeyLayout
    {
        /// <summary>Left mouse Strike, right mouse Parry, left Shift Dodge, F Tap (Space Jump, Q Tea).</summary>
        Mouse = 0,
        /// <summary>J Strike, K Parry, L Dodge, I Tap (Space Jump, Q Tea).</summary>
        Jkl = 1,
    }

    /// <summary>Binding-group lookups for <see cref="KeyLayout"/>: which layout a press came from, and key labels.</summary>
    public static class KeyLayouts
    {
        /// <summary>Binding group of the mouse layout.</summary>
        public const string MOUSE_GROUP = "LayoutMouse";
        /// <summary>Binding group of the J / K / L layout.</summary>
        public const string JKL_GROUP = "LayoutJKL";
        /// <summary>Binding group (and control scheme) of every keyboard and mouse binding.</summary>
        public const string KEYBOARD_GROUP = "Keyboard";

        /// <summary>The binding group of <paramref name="layout"/>.</summary>
        public static string GroupOf(KeyLayout layout) => layout == KeyLayout.Jkl ? JKL_GROUP : MOUSE_GROUP;

        /// <summary>The layout a binding belongs to, or null (shared keys, gamepad).</summary>
        public static KeyLayout? LayoutOf(in InputBinding binding)
        {
            if (HasGroup(binding.groups, MOUSE_GROUP)) return KeyLayout.Mouse;
            if (HasGroup(binding.groups, JKL_GROUP)) return KeyLayout.Jkl;
            return null;
        }

        /// <summary>The layout of the binding that <paramref name="control"/> triggered in <paramref name="action"/>, or null.</summary>
        public static KeyLayout? LayoutOf(InputAction action, InputControl control)
        {
            if (action == null || control == null) return null;
            int index = action.GetBindingIndexForControl(control);
            return index >= 0 ? LayoutOf(action.bindings[index]) : null;
        }

        /// <summary>
        /// Index of the binding whose key the icon shows for <paramref name="action"/> in <paramref name="layout"/>: the
        /// binding of that layout's group, else (Jump, Tea, Interact) the first keyboard / mouse binding that is not part
        /// of a composite. −1 when there is none.
        /// </summary>
        public static int IconBindingIndex(InputAction action, KeyLayout layout)
        {
            if (action == null) return -1;
            string group = GroupOf(layout);
            int shared = -1;
            for (int i = 0; i < action.bindings.Count; i++)
            {
                InputBinding b = action.bindings[i];
                if (b.isComposite || b.isPartOfComposite) continue;
                if (HasGroup(b.groups, group)) return i;
                if (shared < 0 && HasGroup(b.groups, KEYBOARD_GROUP) && LayoutOf(b) == null) shared = i;
            }
            return shared;
        }

        /// <summary>
        /// The label of the key that does <paramref name="action"/> in <paramref name="layout"/>, from the binding itself
        /// (e.g. "RMB", "K", "Space"), so a rebinding in Settings later shows the new key. Empty when there is none.
        /// </summary>
        public static string Label(InputAction action, KeyLayout layout)
        {
            int index = IconBindingIndex(action, layout);
            return index >= 0 ? action.GetBindingDisplayString(index) : string.Empty;
        }

        private static bool HasGroup(string groups, string group)
        {
            if (string.IsNullOrEmpty(groups)) return false;
            foreach (string g in groups.Split(InputBinding.Separator))
                if (g == group) return true;
            return false;
        }
    }
}
