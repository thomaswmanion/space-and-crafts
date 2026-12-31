#if UNITY_EDITOR
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpaceAndCrafts.Debugging
{
    /// <summary>Checks prompt switching with temporary input devices, not physical controller feel.</summary>
    public static class RainbowControlPromptProbe
    {
        public static bool Run(out string report)
        {
            GameObject host = null;
            Keyboard keyboard = null;
            Gamepad gamepad = null;
            try
            {
                host = new GameObject("Temporary prompt probe");
                host.SetActive(false);
                var reader = host.AddComponent<SplatInputReader>();
                var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(
                    "Assets/SpaceAndCrafts/Input/SplatInputActions.inputactions");
                if (asset == null) { report = "Missing Splat input actions."; return false; }
                var serialized = new SerializedObject(reader);
                serialized.FindProperty("inputActions").objectReferenceValue = asset;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                keyboard = InputSystem.AddDevice<Keyboard>();
                gamepad = InputSystem.AddDevice<Gamepad>();
                string[] actions = { "Spray water", "Fit and ride the pinwheel",
                    "Fit and cross the bridge", "Ground pound", "Phase through the station", "Visit" };
                reader.NotifyInputDeviceUsed(keyboard);
                if (reader.ActiveBindingGroup != "Keyboard&Mouse")
                { report = "Keyboard group did not activate."; return false; }
                if (!CheckBindings(reader, asset, actions, "Keyboard&Mouse", out report)) return false;
                reader.NotifyInputDeviceUsed(gamepad);
                if (reader.ActiveBindingGroup != "Gamepad")
                { report = "Gamepad group did not activate."; return false; }
                if (!CheckBindings(reader, asset, actions, "Gamepad", out report)) return false;
                // Null reader exercises the documented keyboard fallback independently of asset bindings.
                if (!RainbowActionPrompts.Hint("Spray water", null).Contains("LMB"))
                { report = "Keyboard fallback missing."; return false; }
                report = "Device groups and regional hints passed with temporary input devices. Physical controls and visual layout remain untested.";
                return true;
            }
            finally
            {
                if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
                if (gamepad != null && gamepad.added) InputSystem.RemoveDevice(gamepad);
                if (host != null)
                {
                    if (Application.isPlaying) Object.Destroy(host);
                    else Object.DestroyImmediate(host);
                }
            }
        }

        private static bool CheckBindings(SplatInputReader reader, InputActionAsset asset,
            string[] instructions, string group, out string report)
        {
            string[] actions = { "WaterGun", "Interact", "Interact", "Jump", "Phase" };
            string[] paths = group == "Gamepad"
                ? new[] { "<Gamepad>/rightTrigger", "<Gamepad>/buttonWest", "<Gamepad>/buttonWest",
                    "<Gamepad>/buttonSouth", "<Gamepad>/leftTrigger" }
                : new[] { "<Mouse>/leftButton", "<Keyboard>/e", "<Keyboard>/e", "<Keyboard>/space", "<Keyboard>/f" };
            for (int i = 0; i < actions.Length; i++)
            {
                var action = asset.FindAction("Player/" + actions[i], false);
                bool found = false;
                if (action != null)
                    foreach (var binding in action.bindings)
                        if (binding.path == paths[i] && !string.IsNullOrEmpty(binding.groups)
                            && System.Array.IndexOf(binding.groups.Split(';'), group) >= 0) found = true;
                string display = reader.GetBindingHint(actions[i], group);
                string hint = RainbowActionPrompts.Hint(instructions[i], reader);
                if (!found || string.IsNullOrWhiteSpace(display) || !hint.Contains("[" + display + "]"))
                { report = group + " binding mismatch: " + actions[i] + " / " + hint; return false; }
                if (instructions[i] == "Ground pound" && (!hint.Contains("+ jump")
                    || !hint.Contains("Jump, then ")))
                { report = group + " missing pound sequence: " + hint; return false; }
            }
            if (RainbowActionPrompts.Hint(instructions[5], reader) != "Walk onto the gold ring")
            { report = group + " visit hint mismatch."; return false; }
            report = null;
            return true;
        }
    }
}
#endif
