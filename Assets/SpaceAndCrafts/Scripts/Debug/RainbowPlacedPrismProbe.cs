#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowPlacedPrismProbe
    {
        private static void Stage(SplatMotor motor, Vector3 p)
        {
            var controller = motor.GetComponent<CharacterController>();
            if (Physics.Raycast(p + Vector3.up * 15f, Vector3.down, out var hit, 40f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
                p.y = hit.point.y + .12f;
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
            var kit = UnityEngine.Object.FindAnyObjectByType<RainbowPortableCraftKit>();
            var relay = UnityEngine.Object.FindAnyObjectByType<RainbowSignalRelay>();
            var workshop = UnityEngine.Object.FindAnyObjectByType<RainbowMaterialWorkshop>();
            if (kit == null || relay == null || workshop == null || relay.IsComplete || kit.PlacementCount != 0)
            { done(false, "Fresh relay and kit required."); yield break; }
            try
            {
                for (int i = 0; i < workshop.MaterialNodeCount; i++) workshop.MaterialNode(i).Interact(motor.gameObject);
                RainbowMaterialRecipePad pad = null;
                for (int i = 0; i < workshop.RecipeCount; i++)
                    if (workshop.Recipe(i).RecipeId == RainbowFieldPairInventions.PrismId) pad = workshop.Recipe(i);
                if (pad == null) { done(false, "Prism recipe missing."); yield break; }
                if (!pad.Built)
                {
                    var interactor = motor.GetComponent<SplatInteractor>();
                    Stage(motor, pad.transform.position + Vector3.back * .7f);
                    float end = Time.time + 8f;
                    while (interactor.CurrentFocus != pad && Time.time < end) yield return null;
                    if (interactor.CurrentFocus != pad) { done(false, "Recipe focus unavailable."); yield break; }
                    input.DebugPulseInteract();
                    end = Time.time + 8f;
                    while (!pad.Built && Time.time < end) yield return null;
                    input.DebugClear();
                    if (!pad.Built) { done(false, "Craft failed."); yield break; }
                }
                // Stage the player behind the intended placement, preserving the real preview calculation.
                Vector3 desired = relay.transform.position + Vector3.left * 2.5f - Vector3.forward * 1.8f;
                var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                Stage(motor, desired - forward * 3.5f);
                yield return null; yield return null;
                if (!kit.BeginPlacement(RainbowFieldPairInventions.PrismId))
                { done(false, "Prism placement rejected."); yield break; }
                yield return null; yield return null;
                for (int i = 0; i < 4 && (!kit.PreviewValid || Vector3.Distance(kit.PreviewPosition, relay.TargetPosition) > 3f); i++)
                {
                    var delta = desired - kit.PreviewPosition; delta.y = 0;
                    Stage(motor, motor.transform.position + delta);
                    yield return null; yield return null;
                }
                if (!kit.PreviewValid || Vector3.Distance(kit.PreviewPosition, relay.TargetPosition) > 3f)
                { done(false, "Placement preview outside receiver range."); yield break; }
                var placedPosition = kit.PreviewPosition;
                input.DebugPulseInteract();
                yield return null; yield return null;
                input.DebugClear();
                RainbowPrismBeacon beacon = null;
                foreach (var candidate in kit.GetComponentsInChildren<RainbowPrismBeacon>())
                    if (Vector3.Distance(candidate.transform.position, placedPosition) < .15f) beacon = candidate;
                if (kit.IsPlacing || kit.PlacementCount != 1 || beacon == null)
                { done(false, "Live placement failed."); yield break; }
                placedPosition = beacon.transform.position;
                bool unlitRejected = !relay.IsComplete && !beacon.IsLit;
                Stage(motor, placedPosition + Vector3.back * 3f);
                float deadline = Time.time + 15f, next = 0f;
                while (!relay.IsComplete && Time.time < deadline)
                {
                    if (Aim(input, camera, beacon.TargetPosition) && Time.time >= next)
                    { input.DebugPulseWaterGun(); next = Time.time + .7f; }
                    yield return null;
                }
                var disk = PlayerProgressSave.Load();
                bool saved = disk.claimedWonderIds != null && disk.claimedWonderIds.Contains(RainbowSignalRelay.RewardId);
                bool placementSaved = false;
                foreach (var record in disk.portableCrafts)
                    if (record != null && record.id == RainbowFieldPairInventions.PrismId
                        && Vector3.Distance(record.position, placedPosition) < .1f && record.prismLit) placementSaved = true;
                if (!unlitRejected || !beacon.IsLit || !relay.IsComplete || relay.Choice != 1 || !saved || !placementSaved)
                { done(false, $"First beacon failed: lit={beacon.IsLit}, choice={relay.Choice}, claim={saved}, lit record={placementSaved}."); yield break; }

                var dial = UnityEngine.Object.FindAnyObjectByType<RainbowPrismSurveyDial>();
                if (dial == null || dial.IsComplete) { done(false, "Fresh survey dial required."); yield break; }
                desired = dial.TargetPosition - Vector3.forward * 1.8f;
                forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                Stage(motor, desired - forward * 3.5f);
                yield return null; yield return null;
                if (!kit.BeginPlacement(RainbowFieldPairInventions.PrismId))
                { done(false, "Second placement rejected."); yield break; }
                yield return null; yield return null;
                for (int i = 0; i < 4 && (!kit.PreviewValid || Vector3.Distance(kit.PreviewPosition, dial.TargetPosition) > 3f); i++)
                {
                    var delta = desired - kit.PreviewPosition; delta.y = 0;
                    Stage(motor, motor.transform.position + delta);
                    yield return null; yield return null;
                }
                if (!kit.PreviewValid || Vector3.Distance(kit.PreviewPosition, dial.TargetPosition) > 3f)
                { done(false, "Second preview outside dial range."); yield break; }
                var secondPosition = kit.PreviewPosition;
                input.DebugPulseInteract();
                yield return null; yield return null;
                input.DebugClear();
                RainbowPrismBeacon second = null;
                foreach (var candidate in kit.GetComponentsInChildren<RainbowPrismBeacon>())
                    if (Vector3.Distance(candidate.transform.position, secondPosition) < .15f) second = candidate;
                if (kit.PlacementCount != 2 || second == null || second == beacon)
                { done(false, "Second live placement failed."); yield break; }
                secondPosition = second.transform.position;
                bool secondUnlit = !second.IsLit && !dial.IsComplete;
                Stage(motor, secondPosition + Vector3.back * 3f);
                deadline = Time.time + 15f; next = 0f;
                while (!dial.IsComplete && Time.time < deadline)
                {
                    if (Aim(input, camera, second.TargetPosition) && Time.time >= next)
                    { input.DebugPulseWaterGun(); next = Time.time + .7f; }
                    yield return null;
                }
                disk = PlayerProgressSave.Load();
                bool secondSaved = false;
                foreach (var record in disk.portableCrafts)
                    if (record != null && record.id == RainbowFieldPairInventions.PrismId
                        && Vector3.Distance(record.position, secondPosition) < .1f && record.prismLit) secondSaved = true;
                bool dialSaved = disk.claimedWonderIds != null && disk.claimedWonderIds.Contains(RainbowPrismSurveyDial.RewardId);
                done(secondUnlit && second.IsLit && dial.IsComplete && secondSaved && dialSaved,
                    $"Relay saved={saved}, first lit record={placementSaved}, second unlit={secondUnlit}, second lit={second.IsLit}, dial complete={dial.IsComplete}, second lit record={secondSaved}, dial saved={dialSaved}. Approaches staged.");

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
