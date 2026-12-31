#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowFieldPairProbe
    {
        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera, Action<bool,string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || motor == null || input == null || camera == null)
            { done(false, "Isolated session and player required."); yield break; }
            var workshop = UnityEngine.Object.FindAnyObjectByType<RainbowMaterialWorkshop>();
            var controller = motor.GetComponent<CharacterController>();
            var interactor = motor.GetComponent<SplatInteractor>();
            var skill = motor.GetComponent<SplatAbilityController>();
            if (workshop == null || controller == null || interactor == null || skill == null)
            { done(false, "Missing workshop or player components."); yield break; }
            RainbowMaterialRecipePad sling = null, prism = null;
            for (int i = 0; i < workshop.RecipeCount; i++)
            {
                var pad = workshop.Recipe(i);
                if (pad.RecipeId == RainbowFieldPairInventions.SlingId) sling = pad;
                if (pad.RecipeId == RainbowFieldPairInventions.PrismId) prism = pad;
            }
            if (sling == null || prism == null || sling.Built || prism.Built)
            { done(false, "Fresh registered pair recipes required."); yield break; }
            Vector2 creekMid = RainbowCreekTrail.TrailPoint(.5f);
            Vector2 creekEnd = RainbowCreekTrail.TrailPoint(1f);
            var fromCreek = new Vector3(creekMid.x, 0f, creekMid.y);
            var toCreek = new Vector3(creekEnd.x, 0f, creekEnd.y);
            var otherRegion = RainbowExpanseLandmarks.RegionCenter(5);
            bool creekForward = RainbowTrailNavigator.TryGetSteeringPoint(fromCreek, toCreek, out var forwardPoint);
            bool reverse = RainbowTrailNavigator.TryGetSteeringPoint(fromCreek, otherRegion, out var reversePoint);
            Vector3 tangent = Vector3.ProjectOnPlane(toCreek - fromCreek, Vector3.up);
            if (!creekForward || !reverse || Vector3.Dot(forwardPoint - fromCreek, tangent) <= 0f
                || Vector3.Dot(reversePoint - fromCreek, tangent) >= 0f)
            { done(false, $"Creek guidance failed: forward={forwardPoint}, reverse={reversePoint}."); yield break; }
            try
            {
                // Stage gathering through the same node interactions used by players.
                for (int i = 0; i < workshop.MaterialNodeCount; i++)
                    workshop.MaterialNode(i).Interact(motor.gameObject);
                foreach (var pad in new[] { sling, prism })
                {
                    Stage(motor, controller, pad.transform.position + Vector3.back * .7f);
                    yield return null; yield return null;
                    if (interactor.CurrentFocus != pad)
                    { done(false, "Recipe focus missing: " + pad.Title); yield break; }
                    input.DebugPulseInteract();
                    float timeout = Time.time + 8f;
                    while (!pad.Built && Time.time < timeout) yield return null;
                    if (!pad.Built) { done(false, "Assembly failed: " + pad.Title); yield break; }
                }
                CraftPinwheelBoost boost = null;
                foreach (var candidate in UnityEngine.Object.FindObjectsByType<CraftPinwheelBoost>())
                    if (candidate.InventionId == RainbowFieldPairInventions.SlingId) { boost = candidate; break; }
                var beacon = UnityEngine.Object.FindAnyObjectByType<RainbowPrismBeacon>();
                if (boost == null || beacon == null || beacon.IsLit)
                { done(false, "Pair results missing or beacon already lit."); yield break; }
                bool launched = false;
                Vector3 launchPlanar = Vector3.zero;
                float launchVertical = 0f;
                Action<SplatMotor> onBoost = m => {
                    if (m != motor) return;
                    launched = true;
                    launchPlanar = m.PlanarVelocity;
                    launchVertical = m.VerticalVelocity;
                };
                boost.Boosted += onBoost;
                try
                {
                    Stage(motor, controller, boost.transform.position + Vector3.back * 3f);
                    float until = Time.time + 5f;
                    while (!launched && Time.time < until)
                    {
                        Vector3 direction = boost.transform.position - motor.transform.position;
                        direction.y = 0f;
                        direction.Normalize();
                        Vector3 forward = camera.transform.forward; forward.y = 0f; forward.Normalize();
                        Vector3 right = camera.transform.right; right.y = 0f; right.Normalize();
                        input.DebugSetMove(new Vector2(Vector3.Dot(direction, right), Vector3.Dot(direction, forward)));
                        yield return null;
                    }
                }
                finally { boost.Boosted -= onBoost; input.DebugClear(); }
                if (!launched) { done(false, "Sling did not launch through movement."); yield break; }
                if (Mathf.Abs(launchPlanar.magnitude - 12f) > .15f || Mathf.Abs(launchVertical - 8.5f) > .15f)
                { done(false, $"Sling launch velocity incorrect: planar={launchPlanar.magnitude:F2}, vertical={launchVertical:F2}."); yield break; }
                Stage(motor, controller, beacon.transform.position + Vector3.back * 4f);
                yield return null;
                float deadline = Time.time + 30f, nextShot = 0;
                int initialHits = skill.WaterHitsForDiagnostics;
                while (!beacon.IsLit && Time.time < deadline)
                {
                    Vector3 local = camera.transform.InverseTransformPoint(beacon.TargetPosition);
                    float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                    float pitch = Mathf.Atan2(local.y, Mathf.Sqrt(local.x*local.x + local.z*local.z)) * Mathf.Rad2Deg;
                    input.DebugSetLook(new Vector2(Mathf.Clamp(yaw / 25f,-1,1), Mathf.Clamp(pitch / 20f,-1,1)));
                    if (Mathf.Abs(yaw) < 2 && Mathf.Abs(pitch) < 2 && Time.time >= nextShot)
                    { input.DebugPulseWaterGun(); nextShot = Time.time + .8f; }
                    yield return null;
                }
                var loaded = PlayerProgressSave.Load();
                bool claim = loaded.claimedWonderIds != null && loaded.claimedWonderIds.Contains(RainbowPrismBeacon.RewardId);
                bool wasRestoring = PlayerProgressSave.ShouldRestoreSessionProgress;
                bool restored;
                PlayerProgressSave.BeginContinueSession();
                try { restored = SecretWonderRegistry.Ensure().RestoreSavedClaim(RainbowPrismBeacon.RewardId); }
                finally { if (!wasRestoring) PlayerProgressSave.BeginFreshSession(); }
                bool passed = beacon.IsLit && claim && restored && skill.WaterHitsForDiagnostics > initialHits;
                done(passed, $"Pairs built, sling velocity={launchPlanar.magnitude:F2}/{launchVertical:F2}, creek directions checked, prism lit={beacon.IsLit}, disk claim={claim}, restored={restored}. Approaches and gathering staged.");
            }
            finally { input.DebugClear(); }
        }

        private static void Stage(SplatMotor motor, CharacterController controller, Vector3 position)
        {
            if (Physics.Raycast(position + Vector3.up * 15f, Vector3.down, out var hit, 40f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)) position.y = hit.point.y + .1f;
            controller.enabled = false; motor.transform.position = position; controller.enabled = true;
            motor.HardResetState(); Physics.SyncTransforms();
        }
    }
}
#endif
