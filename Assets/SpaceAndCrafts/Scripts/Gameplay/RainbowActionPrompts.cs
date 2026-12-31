using SpaceAndCrafts.Player;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Device-aware hints for the regional station actions.</summary>
    public static class RainbowActionPrompts
    {
        private static string Binding(SplatInputReader input, string action, string keyboard, string gamepad)
        {
            bool pad = input != null && input.ActiveBindingGroup == "Gamepad";
            string hint = input != null ? input.GetBindingHint(action, input.ActiveBindingGroup) : null;
            return string.IsNullOrWhiteSpace(hint) ? (pad ? gamepad : keyboard) : hint;
        }

        private static string Pound(SplatInputReader input)
        {
            bool pad = input != null && input.ActiveBindingGroup == "Gamepad";
            string down = input != null ? input.GetCompositePartBindingHint("Move", input.ActiveBindingGroup, "down") : null;
            if (pad)
            {
                string move = input.GetBindingHint("Move", input.ActiveBindingGroup);
                down = string.IsNullOrWhiteSpace(move) ? "Left Stick ↓" : move + " ↓";
            }
            else if (string.IsNullOrWhiteSpace(down)) down = "Down";
            return "[" + Binding(input, "Jump", "Space", "A") + "] Jump, then " + down + " + jump";
        }

        public static string Hint(string instruction, SplatInputReader input)
        {
            switch (instruction)
            {
                case "Spray water":
                    return "[" + Binding(input, "WaterGun", "LMB", "RT") + "] Spray water";
                case "Fit and ride the pinwheel":
                    return "[" + Binding(input, "Interact", "E", "X") + "] Fit, then step into the pinwheel";
                case "Fit and cross the bridge":
                    return "[" + Binding(input, "Interact", "E", "X") + "] Fit, then cross the bridge";
                case "Ground pound":
                    return Pound(input);
                case "Phase through the station":
                    return "[" + Binding(input, "Phase", "F", "LT") + "] Phase through the paper gate";
                default:
                    return "Walk onto the gold ring";
            }
        }
    }
}
