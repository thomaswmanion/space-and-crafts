#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Audio;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowCraftSoundscapeProbe
    {
        public static IEnumerator Run(Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { done(false, "Isolated session required."); yield break; }
            var sound = UnityEngine.Object.FindAnyObjectByType<RainbowCraftSoundscape>();
            var motor = UnityEngine.Object.FindAnyObjectByType<SplatMotor>();
            var yard = UnityEngine.Object.FindAnyObjectByType<RainbowPulleyYard>();
            var controller = motor != null ? motor.GetComponent<CharacterController>() : null;
            if (sound == null || motor == null || controller == null || yard == null)
            { done(false, "Soundscape, player or yard missing."); yield break; }
            var sources = sound.GetComponentsInChildren<AudioSource>(true);
            if (sources.Length != 2 || sources[0].clip == null || sources[1].clip == null
                || !sources[0].loop || !sources[1].loop)
            { done(false, "Expected two baked looping sources."); yield break; }
            var original = motor.transform.position;
            bool enabled = controller.enabled;
            bool motorEnabled = motor.enabled;
            try
            {
                motor.enabled = false;
                controller.enabled = false;
                var near = new Vector3(-245f, RainbowExpanseTerrain.HeightAt(-245f,187f), 187f);
                motor.transform.position = near;
                yield return new WaitForSecondsRealtime(1.4f);
                float nearGain = sound.WindGainForDiagnostics;
                motor.transform.position = new Vector3(-55f, RainbowExpanseTerrain.HeightAt(-55f, 31f), 31f);
                yield return new WaitForSecondsRealtime(1.4f);
                float farGain = sound.WindGainForDiagnostics;
                bool audible = AudioPreferences.EffectiveAmbientGain > .01f;
                bool distance = audible ? nearGain > .01f * AudioPreferences.EffectiveAmbientGain && farGain < nearGain * .1f
                    : nearGain < .001f && farGain < .001f;
                motor.transform.position = yard.transform.position;
                if (!yard.IsComplete)
                {
                    if (yard.Ratio == 1) yard.SelectRatio();
                    yard.ReceiveWaterShot(yard.transform.position, Vector3.forward, .8f);
                }
                yield return new WaitForSecondsRealtime(.2f);
                float pulleyGain = sound.PulleyGainForDiagnostics;
                bool pulley = yard.IsComplete || !audible || pulleyGain > 0f;
                done(distance && pulley, $"Baked sources=2, ambient gain={AudioPreferences.EffectiveAmbientGain:F3}, "
                    + $"wind near/far={nearGain:F4}/{farGain:F4}, pulley active gain={pulleyGain:F4}. "
                    + "Staged position and direct pulley callback; listening quality and device output untested.");
            }
            finally
            {
                if (motor != null) motor.transform.position = original;
                if (controller != null) controller.enabled = enabled;
                if (motor != null) motor.HardResetState();
                if (motor != null) motor.enabled = motorEnabled;
                Physics.SyncTransforms();
            }
        }
    }
}
#endif
