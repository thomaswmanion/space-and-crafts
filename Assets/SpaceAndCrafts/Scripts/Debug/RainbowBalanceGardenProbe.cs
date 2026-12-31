#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowBalanceGardenProbe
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

        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera, Action<bool,string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || motor == null || input == null || camera == null)
            { done(false, "Isolated player required."); yield break; }
            var garden = UnityEngine.Object.FindAnyObjectByType<RainbowBalanceGarden>();
            var trail = UnityEngine.Object.FindAnyObjectByType<RainbowBalanceTrail>();
            var workshop = UnityEngine.Object.FindAnyObjectByType<RainbowMaterialWorkshop>();
            if (garden == null || workshop == null || trail == null || trail.MarkCount == 0
                || Vector2.Distance(trail.EndPosition, new Vector2(garden.transform.position.x, garden.transform.position.z)) > 2f)
            { done(false, "Garden, workshop or grounded trail marks missing."); yield break; }
            try
            {
                for (int i = 0; i < workshop.MaterialNodeCount; i++)
                    workshop.MaterialNode(i).Interact(motor.gameObject);
                RainbowMaterialRecipePad pad = null;
                for (int i = 0; i < workshop.RecipeCount; i++)
                    if (workshop.Recipe(i).RecipeId == RainbowFieldPairInventions.JetId) pad = workshop.Recipe(i);
                if (pad == null) { done(false, "Pressure Jet recipe missing."); yield break; }
                if (!pad.Built)
                {
                    var interactor = motor.GetComponent<SplatInteractor>();
                    Stage(motor, pad.transform.position + Vector3.back * .7f);
                    float deadline = Time.time + 5f;
                    while (interactor.CurrentFocus != pad && Time.time < deadline) yield return null;
                    if (interactor.CurrentFocus != pad) { done(false, "Recipe focus unavailable."); yield break; }
                    input.DebugPulseInteract();
                    deadline = Time.time + 8f;
                    while (!pad.Built && Time.time < deadline) yield return null;
                    input.DebugClear();
                }
                var target = garden.TargetPositionLeft;
                Stage(motor, target + Vector3.back * 3f);
                float end = Time.time + 15f, next = 0f;
                while (!garden.IsRaised && Time.time < end)
                {
                    if (Aim(input, camera, target) && Time.time >= next)
                    { input.DebugPulseWaterGun(); next = Time.time + .7f; }
                    yield return null;
                }
                input.DebugClear();
                if (!garden.IsRaised) { done(false, $"Pad not raised, fill={garden.LeftFill:F2}."); yield break; }
                Stage(motor, garden.TargetPositionRight + Vector3.back * 3f);
                target = garden.TargetPositionRight;
                end = Time.time + 10f;
                while (garden.IsRaised && Time.time < end)
                {
                    if (Aim(input, camera, target) && Time.time >= next)
                    { input.DebugPulseWaterGun(); next = Time.time + .7f; }
                    yield return null;
                }
                bool lowered = !garden.IsRaised;
                Stage(motor, garden.TargetPositionLeft + Vector3.back * 3f);
                target = garden.TargetPositionLeft;
                end = Time.time + 15f;
                while (!garden.IsRaised && Time.time < end)
                {
                    if (Aim(input, camera, target) && Time.time >= next)
                    { input.DebugPulseWaterGun(); next = Time.time + .7f; }
                    yield return null;
                }
                input.DebugClear();
                if (!lowered || !garden.IsRaised) { done(false, "Counterweight reversal failed."); yield break; }
                var jet = garden.Jet;
                end = Time.time + 5f;
                while (jet == null && Time.time < end) { jet = garden.Jet; yield return null; }
                if (jet == null) { done(false, "Crafted jet missing."); yield break; }
                string landings = "";
                for (int attempt = 0; attempt < 3 && !garden.IsComplete; attempt++)
                {
                    Stage(motor, garden.LaunchPosition);
                    end = Time.time + 5f;
                    int before = jet.LaunchCountForDiagnostics;
                    while (jet.LaunchCountForDiagnostics == before && Time.time < end)
                    {
                        if (Aim(input, camera, jet.TargetPosition) && Time.time >= next)
                        { input.DebugPulseWaterGun(); next = Time.time + .7f; }
                        yield return null;
                    }
                    input.DebugClear();
                    end = Time.time + 2f;
                    while (!garden.IsComplete && Time.time < end) yield return null;
                    landings += $" [{motor.LastLandingPosition:F2}, crafted={motor.LastLandingFromCraftedLaunch}, " +
                        $"launches={jet.LaunchCountForDiagnostics}, pad={garden.LandingPosition:F2}]";
                }
                var disk = PlayerProgressSave.Load();
                bool saved = disk.claimedWonderIds != null && disk.claimedWonderIds.Contains(RainbowBalanceGarden.RewardId);
                done(garden.IsComplete && saved && lowered, $"Raised={garden.IsRaised}, lowered={lowered}, complete={garden.IsComplete}, saved={saved}, trail marks={trail.MarkCount}. Approaches staged. {landings}");
            }
            finally { input.DebugClear(); }
        }
    }
}
#endif
