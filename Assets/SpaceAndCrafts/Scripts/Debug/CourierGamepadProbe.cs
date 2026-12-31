#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace SpaceAndCrafts.Debugging
{
    public static class CourierGamepadProbe
    {
        public static IEnumerator Run(SplatInputReader input, Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || input == null || input.ActionAsset == null)
            {
                done(false, "Isolated session and configured player input required.");
                yield break;
            }

            var map = input.ActionAsset.FindActionMap("Player");
            var water = map?.FindAction("WaterGun");
            var look = map?.FindAction("Look");
            if (water == null || look == null || !water.enabled || !look.enabled)
            {
                done(false, "Player WaterGun and Look actions must be enabled.");
                yield break;
            }

            var oldPad = Gamepad.current;
            var oldKeyboard = Keyboard.current;
            string oldGroup = input.ActiveBindingGroup;
            Gamepad pad = null;
            bool pressed = false, held = false, released = false, stick = false, centered = false;
            try
            {
                pad = InputSystem.AddDevice<Gamepad>();
                var state = new GamepadState { rightTrigger = 1f, rightStick = new Vector2(.7f, .35f) };
                InputSystem.QueueStateEvent(pad, state);
                for (int i = 0; i < 8; i++)
                {
                    yield return null;
                    pressed |= input.WaterGunPressedThisFrame && water.activeControl?.device == pad;
                    held |= input.WaterGunHeld && water.activeControl?.device == pad;
                    stick |= input.LookIsGamepadStick && input.Look.x > .2f
                        && input.Look.y > .05f && look.activeControl?.device == pad;
                }
                InputSystem.QueueStateEvent(pad, new GamepadState());
                for (int i = 0; i < 8; i++)
                {
                    yield return null;
                    released |= !input.WaterGunHeld && !water.IsPressed();
                    centered |= input.Look.sqrMagnitude < .01f;
                }
            }
            finally
            {
                if (pad != null && pad.added) InputSystem.RemoveDevice(pad);
                if (oldPad != null && oldPad.added) oldPad.MakeCurrent();
                if (oldGroup == "Gamepad" && oldPad != null && oldPad.added)
                    input.NotifyInputDeviceUsed(oldPad);
                else if (oldKeyboard != null && oldKeyboard.added)
                    input.NotifyInputDeviceUsed(oldKeyboard);
            }
            done(pressed && held && released && stick && centered,
                $"Gamepad WaterGun pressed={pressed}, held={held}, released={released}; right stick={stick}, centered={centered}. Virtual device only.");
        }
    }
}
#endif
