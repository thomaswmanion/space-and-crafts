#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowAtlasControllerProbe
    {
        private static object Read(RainbowExpanseAtlas atlas, string field)
            => typeof(RainbowExpanseAtlas).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(atlas);

        private static void Write(RainbowExpanseAtlas atlas, string field, object value)
            => typeof(RainbowExpanseAtlas).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(atlas, value);

        private static IEnumerator Press(Gamepad pad, GamepadButton button)
        {
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(button));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;
            yield return null;
        }

        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Action<bool, string> done)
        {
            var atlas = UnityEngine.Object.FindAnyObjectByType<RainbowExpanseAtlas>();
            if (motor == null || input == null || atlas == null || atlas.IsOpen)
            { done(false, "Missing player or closed atlas required."); yield break; }
            var originalPad = Gamepad.current;
            string originalGroup = input.ActiveBindingGroup;
            object section = Read(atlas, "section"), selected = Read(atlas, "selected");
            object waypoint = Read(atlas, "waypoint"), waypointSection = Read(atlas, "waypointSection");
            var pad = InputSystem.AddDevice<Gamepad>();
            bool passed = false;
            string report = "Atlas did not open with Select.";
            try
            {
                pad.MakeCurrent();
                yield return Press(pad, GamepadButton.Select);
                if (atlas.IsOpen)
                {
                    object before = Read(atlas, "section");
                    yield return Press(pad, GamepadButton.DpadRight);
                    report = "D-pad did not change atlas section.";
                    if (atlas.IsOpen && !Equals(before, Read(atlas, "section")))
                    {
                        int index = (int)Read(atlas, "selected");
                        yield return Press(pad, GamepadButton.DpadDown);
                        report = "D-pad did not change selection.";
                        if ((int)Read(atlas, "selected") != index)
                        {
                            int expected = (int)Read(atlas, "selected");
                            yield return Press(pad, GamepadButton.South);
                            report = "South did not set waypoint and close atlas.";
                            if (!atlas.IsOpen && (int)Read(atlas, "waypoint") == expected)
                            {
                                yield return Press(pad, GamepadButton.Select);
                                if (atlas.IsOpen) yield return Press(pad, GamepadButton.East);
                                passed = !atlas.IsOpen;
                                report = passed ? "Virtual gamepad opened atlas, changed section and selection, set waypoint and closed with East."
                                    : "East did not close atlas.";
                            }
                        }
                    }
                }
            }
            finally
            {
                if (atlas != null)
                {
                    if (atlas.IsOpen) atlas.CloseMap();
                    Write(atlas, "section", section);
                    Write(atlas, "selected", selected);
                    Write(atlas, "waypoint", waypoint);
                    Write(atlas, "waypointSection", waypointSection);
                }
                if (pad != null && pad.added) InputSystem.RemoveDevice(pad);
                if (originalPad != null && originalPad.added) originalPad.MakeCurrent();
                if (input != null && originalGroup == "Keyboard&Mouse" && Keyboard.current != null)
                    input.NotifyInputDeviceUsed(Keyboard.current);
            }
            done(passed, report);
        }
    }
}
#endif
