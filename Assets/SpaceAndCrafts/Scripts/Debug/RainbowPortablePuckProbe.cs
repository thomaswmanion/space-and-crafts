#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowPortablePuckProbe
    {
        public static IEnumerator Run(SplatMotor motor, Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || motor == null)
            { done(false, "Isolated session or motor missing."); yield break; }
            var session = UnityEngine.Object.FindAnyObjectByType<LevelSession>();
            if (RainbowPortableCraftKit.IsUnlocked(RainbowMagneticPuck.PortableId, session))
            { done(false, "Puck unexpectedly unlocked in fresh profile."); yield break; }
            var p = motor.transform.position + motor.transform.right * 4f;
            if (!Physics.Raycast(p + Vector3.up * 8f, Vector3.down, out var hit, 16f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
            { done(false, "No ground for puck."); yield break; }
            p.y = hit.point.y + .32f;
            var kit = UnityEngine.Object.FindAnyObjectByType<RainbowPortableCraftKit>();
            if (kit == null) { done(false, "Placement kit missing."); yield break; }
            var record = kit.StagePlacementForAcceptance(RainbowMagneticPuck.PortableId, p);
            PortableCraftRecord reel = null;
            PortableCraftRecord restoredRecord = null;
            try
            {
                if (record == null || !PlayerProgressSave.RecordPortableCraft(record))
                { done(false, "Could not stage and save puck."); yield break; }
                var puck = kit.PlacementObjectAt(kit.PlacementCount - 1).GetComponent<RainbowMagneticPuck>();
                if (puck == null) { done(false, "Kit did not spawn a puck."); yield break; }
                Physics.SyncTransforms();
                bool pushed = puck.ReceiveWaterShot(p, Vector3.forward, 0f);
                float pushDistance = Vector3.Distance(p, puck.transform.position);
                var afterPush = puck.transform.position;
                reel = kit.StagePlacementForAcceptance(RainbowMagnetReel.Id, p - Vector3.forward * 1.5f);
                if (reel == null) { done(false, "Could not stage reel."); yield break; }
                Physics.SyncTransforms();
                // Reel motion and save debounce use scaled time. Editor hitches or
                // a slow time scale can make a wall-clock wait end too early.
                float scaledStart = Time.time;
                float realStart = Time.unscaledTime;
                while (Time.time - scaledStart < 3.5f && Time.unscaledTime - realStart < 20f)
                    yield return null;
                float pullDistance = Vector3.Distance(afterPush, puck.transform.position);
                string stopReason = puck.MovementStopForDiagnostics;
                float scaledElapsed = Time.time - scaledStart;
                float realElapsed = Time.unscaledTime - realStart;
                var disk = PlayerProgressSave.Load();
                var saved = disk.portableCrafts?.Find(r => r != null && r.id == record.id);
                bool persisted = saved != null && Vector3.Distance(saved.position, puck.transform.position) < .2f;
                kit.ClearStagedPlacementForAcceptance(reel);
                reel = null;
                kit.ClearStagedPlacementForAcceptance(record);
                restoredRecord = saved != null
                    ? kit.StagePlacementForAcceptance(saved.id, saved.position, saved.yaw) : null;
                var restoredObject = restoredRecord != null ? kit.PlacementObjectAt(kit.PlacementCount - 1) : null;
                bool restored = restoredObject != null
                    && restoredObject.GetComponent<RainbowMagneticPuck>() != null
                    && Vector3.Distance(restoredObject.transform.position, saved.position) < .01f;
                done(pushed && pushDistance > .3f && pullDistance > .3f && persisted && restored,
                    $"push={pushDistance:F2}m pull={pullDistance:F2}m saved={persisted} restored={restored} " +
                    $"scaled={scaledElapsed:F2}s real={realElapsed:F2}s timeScale={Time.timeScale:F2} stop={stopReason}; " +
                    "staged ground and direct water handler.");
            }
            finally
            {
                kit.ClearStagedPlacementForAcceptance(reel);
                kit.ClearStagedPlacementForAcceptance(record);
                kit.ClearStagedPlacementForAcceptance(restoredRecord);
                if (record != null) PlayerProgressSave.RemovePortableCraft(record);
            }
        }
    }
}
#endif
