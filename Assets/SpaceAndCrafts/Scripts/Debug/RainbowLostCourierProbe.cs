#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowLostCourierProbe
    {
        // Production handlers are invoked directly. Movement to the depot is staged.
        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera,
            Action<bool, string> done)
        {
            var quest = UnityEngine.Object.FindAnyObjectByType<RainbowLostCourier>();
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || motor == null ||
                quest == null || quest.Stage != 0)
            { done(false, "Fresh isolated courier quest and player required."); yield break; }
            var flocks = UnityEngine.Object.FindAnyObjectByType<RainbowPaperFlocks>();
            yield return null;
            var filters = flocks != null ? flocks.GetComponentsInChildren<MeshFilter>() : null;
            bool flockMesh = filters != null && filters.Length > 0 && filters[0].sharedMesh != null;
            var firstVertex = flockMesh ? filters[0].sharedMesh.vertices[0] : Vector3.zero;
            yield return new WaitForSeconds(.4f);
            bool flockMotion = flockMesh && filters[0] != null
                && (filters[0].sharedMesh.vertices[0] - firstVertex).sqrMagnitude > .00001f;
            if (!flockMotion) { done(false, "Regional paper flock mesh or motion unavailable."); yield break; }
            if (quest.StartEscort())
            { done(false, "Escort started before washing."); yield break; }
            quest.Inspect();
            var rig = UnityEngine.Object.FindAnyObjectByType<SpaceAndCrafts.Cameras.PlatformingCameraRig>();
            bool framed = rig != null && rig.GuideActiveForDiagnostics;
            if (!framed) { done(false, "Courier inspection did not frame the socket."); yield break; }
            if (!quest.RepairWater() || quest.Stage != 1)
            { done(false, "Water repair failed."); yield break; }
            if (quest.StartEscort())
            { done(false, "Escort started without a craft."); yield break; }
            var kit = UnityEngine.Object.FindAnyObjectByType<RainbowPortableCraftKit>();
            if (kit == null || kit.ManagedCount != 0)
            { done(false, "Fresh isolated portable kit required."); yield break; }
            var center = quest.CourierPosition;
            var far = kit.StagePlacementForAcceptance("rainbow_windcloth_lift", center + Vector3.right * 12f);
            bool farRejected = far != null && !quest.StartEscort();
            kit.ClearStagedPlacementForAcceptance(far);
            var span = kit.StagePlacementForAcceptance("rainbow_spring_span", center + Vector3.right * 3f);
            bool spanAccepted = span != null && quest.HasNearbyRepairPlacement();
            var lift = kit.StagePlacementForAcceptance("rainbow_windcloth_lift", center + Vector3.right * 3f);
            bool liftAccepted = lift != null && quest.HasNearbyRepairPlacement();
            // Keep the span in the scene throughout the actual escort Update.
            // Remove the alternative and wait for its colliders to be destroyed.
            kit.ClearStagedPlacementForAcceptance(lift);
            yield return null;
            Physics.SyncTransforms();
            if (!farRejected || !spanAccepted || !liftAccepted || !quest.StartEscort(motor.gameObject) || quest.Stage != 2)
            {
                kit.ClearStagedPlacementForAcceptance(span);
                done(false, $"Placement checks: farRejected={farRejected}, span={spanAccepted}, lift={liftAccepted}, stage={quest.Stage}.");
                yield break;
            }
            // Exercise the real Update path with the player beside the placed
            // invention. Restore the player even if the coroutine is stopped.
            var original = motor.transform.position;
            var rotation = motor.transform.rotation;
            var controller = motor.GetComponent<CharacterController>();
            bool controllerEnabled = controller != null && controller.enabled;
            var before = quest.CourierPosition;
            Vector3 leaderPoint = Vector3.MoveTowards(before, quest.DepotPosition, 6f);
            if (Physics.Raycast(leaderPoint + Vector3.up * 20f, Vector3.down, out var ground, 45f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
                leaderPoint.y = ground.point.y + .1f;
            bool premature = quest.Deliver();
            bool follows = false;
            bool edgeCases = true;
            var courierBody = quest.transform.Find("Courier");
            PortableCraftRecord edgeSpan = null;
            try
            {
                // Exercise real Update beside differently oriented deck edges.
                // Restore the courier between cases and retain the original span
                // for the full route below.
                if (courierBody == null) edgeCases = false;
                else
                {
                    kit.ClearStagedPlacementForAcceptance(span);
                    yield return null;
                    float[] angles = { 0f, 45f, 90f, 135f };
                    for (int i = 0; i < angles.Length; i++)
                    {
                        edgeSpan = kit.StagePlacementForAcceptance("rainbow_spring_span",
                            before + Vector3.right * (i % 2 == 0 ? 2f : 3f), angles[i]);
                        Physics.SyncTransforms();
                        leaderPoint = Vector3.MoveTowards(before, quest.DepotPosition, 5f);
                        if (controllerEnabled) controller.enabled = false;
                        motor.transform.position = leaderPoint;
                        motor.HardResetState();
                        if (controllerEnabled) controller.enabled = true;
                        Physics.SyncTransforms();
                        float until = Time.time + 1.5f;
                        while (Time.time < until && (quest.CourierPosition - before).sqrMagnitude < .04f)
                            yield return null;
                        edgeCases &= edgeSpan != null && (quest.CourierPosition - before).sqrMagnitude >= .04f;
                        courierBody.position = before;
                        courierBody.rotation = Quaternion.identity;
                        kit.ClearStagedPlacementForAcceptance(edgeSpan);
                        edgeSpan = null;
                        yield return null;
                        Physics.SyncTransforms();
                    }
                    span = kit.StagePlacementForAcceptance("rainbow_spring_span", center + Vector3.right * 3f);
                    edgeCases &= span != null;
                }
                // Move a staged leader ahead of the courier throughout the route.
                // The courier itself advances only through its production Update.
                float deadline = Time.time + 20f;
                float nextLeaderMove = 0f;
                while (Time.time < deadline && Vector3.Distance(quest.CourierPosition, quest.DepotPosition) > 2f)
                {
                    if (Time.time >= nextLeaderMove)
                    {
                        leaderPoint = Vector3.MoveTowards(quest.CourierPosition, quest.DepotPosition, 5f);
                        if (Physics.Raycast(leaderPoint + Vector3.up * 20f, Vector3.down, out var support, 45f,
                            SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
                            leaderPoint.y = support.point.y + .1f;
                        if (controllerEnabled) controller.enabled = false;
                        motor.transform.position = leaderPoint;
                        motor.HardResetState();
                        if (controllerEnabled) controller.enabled = true;
                        Physics.SyncTransforms();
                        nextLeaderMove = Time.time + .2f;
                    }
                    yield return null;
                }
                follows = (quest.CourierPosition - before).sqrMagnitude > .04f
                    && Vector3.Distance(quest.CourierPosition, quest.DepotPosition) <= 2f;
            }
            finally
            {
                kit.ClearStagedPlacementForAcceptance(edgeSpan);
                if (courierBody != null && !follows) courierBody.position = before;
                if (controllerEnabled) controller.enabled = false;
                motor.transform.SetPositionAndRotation(original, rotation);
                motor.HardResetState();
                if (controllerEnabled) controller.enabled = true;
                Physics.SyncTransforms();
            }
            bool checkpointWritten = PlayerProgressSave.RecordFieldCheckpoint(RainbowLostCourier.RewardId, quest.CourierPosition);
            var checkpointDisk = PlayerProgressSave.Load();
            bool checkpointSaved = checkpointDisk.fieldQuestProgress != null
                && checkpointDisk.fieldQuestProgress.Exists(e => e != null && e.id == RainbowLostCourier.RewardId
                    && e.hasCheckpoint && (e.checkpoint - quest.CourierPosition).sqrMagnitude < .01f);
            bool checkpointRestored = CheckReconstruction(2, quest.CourierPosition);
            bool delivered = quest.Deliver();
            var disk = PlayerProgressSave.Load();
            bool saved = disk.claimedWonderIds != null && disk.claimedWonderIds.Contains(RainbowLostCourier.RewardId);
            bool completionRestored = CheckReconstruction(3, quest.DepotPosition);
            kit.ClearStagedPlacementForAcceptance(span);
            bool gamepadPassed = false;
            string gamepadReport = null;
            yield return CourierGamepadProbe.Run(input, (ok, msg) => { gamepadPassed = ok; gamepadReport = msg; });
            done(edgeCases && gamepadPassed && checkpointRestored && completionRestored && follows && checkpointWritten && checkpointSaved && !premature && delivered && quest.IsComplete && saved,
                $"Flock motion={flockMotion}, framed={framed}; courier farRejected={farRejected}, span={spanAccepted}, lift={liftAccepted}, follows={follows}, deckEdges={edgeCases}, checkpoint={checkpointWritten && checkpointSaved}, reconstructed={checkpointRestored}/{completionRestored}, premature={premature}, delivered={delivered}, complete={quest.IsComplete}, saved={saved}. " +
                $"Gamepad: {gamepadReport} Production Update tested along the route with a staged leader and placed craft; player restored. Placement, water and leader movement staged.");
        }
        private static bool CheckReconstruction(int stage, Vector3 expected)
        {
            bool wasRestoring = PlayerProgressSave.ShouldRestoreSessionProgress;
            var parent = new GameObject("Isolated courier reconstruction");
            try
            {
                // Load replaces the cache with the on-disk data before exercising
                // the same factory used when entering the world.
                PlayerProgressSave.Load();
                PlayerProgressSave.BeginContinueSession();
                RainbowLostCourier.Create(parent.transform);
                var restored = parent.GetComponentInChildren<RainbowLostCourier>();
                return restored != null && restored.Stage == stage
                    && (restored.CourierPosition - expected).sqrMagnitude < .04f;
            }
            finally
            {
                parent.SetActive(false);
                UnityEngine.Object.Destroy(parent);
                if (!wasRestoring) PlayerProgressSave.BeginFreshSession();
            }
        }
    }
}
#endif
