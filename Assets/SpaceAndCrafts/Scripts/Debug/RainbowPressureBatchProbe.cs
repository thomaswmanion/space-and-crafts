#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowPressureBatchProbe
    {
        private static void Stage(SplatMotor motor, Vector3 position)
        {
            var controller = motor.GetComponent<CharacterController>();
            if (Physics.Raycast(position + Vector3.up * 15f, Vector3.down, out var hit, 40f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
                position.y = hit.point.y + .12f;
            controller.enabled = false;
            motor.transform.position = position;
            controller.enabled = true;
            motor.HardResetState();
            Physics.SyncTransforms();
        }

        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera, Action<bool,string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || motor == null || input == null || camera == null)
            { done(false, "Isolated player required."); yield break; }
            var workshop = UnityEngine.Object.FindAnyObjectByType<RainbowMaterialWorkshop>();
            var trial = UnityEngine.Object.FindAnyObjectByType<RainbowPressureTrial>();
            var kit = UnityEngine.Object.FindAnyObjectByType<RainbowPortableCraftKit>();
            var interactor = motor.GetComponent<SplatInteractor>();
            if (workshop == null || trial == null || kit == null || interactor == null)
            { done(false, "Field systems missing."); yield break; }
            RainbowMaterialRecipePad pad = null;
            for (int i = 0; i < workshop.RecipeCount; i++)
                if (workshop.Recipe(i).RecipeId == RainbowFieldPairInventions.JetId) pad = workshop.Recipe(i);
            if (pad == null || pad.Built) { done(false, "Fresh Pressure Jet recipe required."); yield break; }
            try
            {
                for (int i = 0; i < workshop.MaterialNodeCount; i++)
                    workshop.MaterialNode(i).Interact(motor.gameObject);
                Stage(motor, pad.transform.position + Vector3.back * .7f);
                float deadline = Time.time + 5f;
                while (interactor.CurrentFocus != pad && Time.time < deadline) yield return null;
                if (interactor.CurrentFocus != pad) { done(false, "Pressure recipe focus unavailable."); yield break; }
                input.DebugPulseInteract();
                deadline = Time.time + 8f;
                while (!pad.Built && Time.time < deadline) yield return null;
                input.DebugClear();
                deadline = Time.time + 5f;
                while ((trial.Jet == null || trial.LandingPosition == Vector3.zero) && Time.time < deadline) yield return null;
                var jet = trial.Jet;
                if (!pad.Built || jet == null || trial.LandingPosition == Vector3.zero)
                { done(false, "Recipe or landing platform missing."); yield break; }
                string landings = "";
                for (int attempt = 0; attempt < 3 && !trial.IsComplete; attempt++)
                {
                    Stage(motor, jet.transform.position - jet.LaunchDirection * .9f);
                    float nextShot = 0f;
                    deadline = Time.time + 4f;
                    while (!trial.IsComplete && Time.time < deadline)
                    {
                        var local = camera.transform.InverseTransformPoint(jet.TargetPosition);
                        float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                        float pitch = Mathf.Atan2(local.y, Mathf.Sqrt(local.x*local.x + local.z*local.z)) * Mathf.Rad2Deg;
                        input.DebugSetLook(new Vector2(Mathf.Clamp(yaw/25f,-1,1), Mathf.Clamp(pitch/20f,-1,1)));
                        if (Mathf.Abs(yaw) < 2f && Mathf.Abs(pitch) < 2f && Time.time >= nextShot)
                        { input.DebugPulseWaterGun(); nextShot = Time.time + .7f; }
                        yield return null;
                        if (jet.LastLaunchTimeForDiagnostics > Time.time - .2f) break;
                    }
                    input.DebugClear();
                    deadline = Time.time + 2.2f;
                    while (!trial.IsComplete && Time.time < deadline) yield return null;
                    landings += $" [{motor.LastLandingPosition:F2}, crafted={motor.LastLandingFromCraftedLaunch}, " +
                        $"age={Time.time-motor.LastLandingTime:F2}, pad={trial.LandingPosition:F2}]";
                }
                bool landed = trial.IsComplete && jet.LaunchCountForDiagnostics > 0;
                Stage(motor, RainbowMaterialWorkshop.Ground(-490f, 65f));
                bool began = kit.BeginPlacement(RainbowFieldPairInventions.JetId);
                yield return null; yield return null;
                bool placed = began && kit.PreviewValid && kit.ConfirmPlacement();
                bool saved = false;
                var disk = PlayerProgressSave.Load();
                if (disk.portableCrafts != null)
                    foreach (var record in disk.portableCrafts)
                        if (record != null && record.id == RainbowFieldPairInventions.JetId) saved = true;
                bool removed = placed && kit.RemoveLastPlacement();
                done(landed && placed && saved && removed,
                    $"Pressure jet built={pad.Built}, launches={jet.LaunchCountForDiagnostics}, landing={landed}, portable={placed}, saved={saved}, removed={removed}. Landing samples{landings}");
            }
            finally
            {
                if (kit != null && kit.IsPlacing) kit.CancelPlacement();
                input.DebugClear();
            }
        }
    }
}
#endif
