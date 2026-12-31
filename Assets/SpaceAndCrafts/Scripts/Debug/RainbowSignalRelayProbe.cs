#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowSignalRelayProbe
    {
        private static void Stage(SplatMotor motor, Vector3 p)
        {
            var controller = motor.GetComponent<CharacterController>();
            if (Physics.Raycast(p + Vector3.up * 15f, Vector3.down, out var hit, 40f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)) p.y = hit.point.y + .12f;
            controller.enabled = false; motor.transform.position = p; controller.enabled = true;
            motor.HardResetState(); Physics.SyncTransforms();
        }

        private static bool Aim(SplatInputReader input, Camera camera, Vector3 point)
        {
            var local = camera.transform.InverseTransformPoint(point);
            float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            float pitch = Mathf.Atan2(local.y, Mathf.Sqrt(local.x*local.x + local.z*local.z)) * Mathf.Rad2Deg;
            input.DebugSetLook(new Vector2(Mathf.Clamp(yaw/25f,-1,1), Mathf.Clamp(pitch/20f,-1,1)));
            return Mathf.Abs(yaw) < 2f && Mathf.Abs(pitch) < 2f;
        }

        // The portable prism branch is covered by RainbowPlacedPrismProbe.
        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera,
            Action<bool,string> done, int choice = 2)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || motor == null || input == null || camera == null)
            { done(false, "Isolated player required."); yield break; }
            var relay = UnityEngine.Object.FindAnyObjectByType<RainbowSignalRelay>();
            var workshop = UnityEngine.Object.FindAnyObjectByType<RainbowMaterialWorkshop>();
            if (relay == null || workshop == null || relay.IsComplete || choice != 2)
            { done(false, "Fresh relay and workshop required."); yield break; }
            try
            {
                string id = RainbowFieldPairInventions.JetId;
                for (int i = 0; i < workshop.MaterialNodeCount; i++)
                    workshop.MaterialNode(i).Interact(motor.gameObject);
                RainbowMaterialRecipePad pad = null;
                for (int i = 0; i < workshop.RecipeCount; i++)
                    if (workshop.Recipe(i).RecipeId == id) pad = workshop.Recipe(i);
                if (pad == null) { done(false, "Recipe missing."); yield break; }
                if (!pad.Built)
                {
                    var interactor = motor.GetComponent<SplatInteractor>();
                    Stage(motor, pad.transform.position + Vector3.back * .7f);
                    float end = Time.time + 5f;
                    while (interactor.CurrentFocus != pad && Time.time < end) yield return null;
                    if (interactor.CurrentFocus != pad) { done(false, "Recipe focus unavailable."); yield break; }
                    input.DebugPulseInteract();
                    end = Time.time + 8f;
                    while (!pad.Built && Time.time < end) yield return null;
                    input.DebugClear();
                    if (!pad.Built) { done(false, "Craft failed."); yield break; }
                }
                var jet = relay.GetComponentInChildren<RainbowPressureJet>(true);
                if (jet == null) { done(false, "Relay jet missing."); yield break; }
                Vector3 target = jet.TargetPosition;
                Stage(motor, jet.transform.position + Vector3.back*2f);
                float deadline = Time.time + 15f, next = 0f;
                while (!relay.IsComplete && Time.time < deadline)
                {
                    if (Aim(input, camera, target) && Time.time >= next)
                    { input.DebugPulseWaterGun(); next = Time.time + .7f; }
                    yield return null;
                }
                input.DebugClear();
                var disk = PlayerProgressSave.Load();
                bool saved = disk.claimedWonderIds != null && disk.claimedWonderIds.Contains(RainbowSignalRelay.RewardId);
                done(relay.IsComplete && relay.Choice == choice && saved,
                    $"Choice={relay.Choice}, expected={choice}, complete={relay.IsComplete}, saved={saved}, launches={jet.LaunchCountForDiagnostics}. Approaches staged.");
            }
            finally { input.DebugClear(); }
        }
    }
}
#endif
