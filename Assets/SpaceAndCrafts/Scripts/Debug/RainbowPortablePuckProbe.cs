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
        private static bool Ground(Vector3 p, out Vector3 ground)
        {
            ground = p;
            if (!Physics.Raycast(p + Vector3.up * 8f, Vector3.down, out var hit, 16f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore) || hit.normal.y < .88f)
                return false;
            ground.y = hit.point.y;
            return true;
        }

        public static IEnumerator Run(SplatMotor motor, Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || motor == null)
            { done(false, "Isolated session or motor missing."); yield break; }
            var kit = UnityEngine.Object.FindAnyObjectByType<RainbowPortableCraftKit>();
            if (kit == null) { done(false, "Placement kit missing."); yield break; }
            var session = UnityEngine.Object.FindAnyObjectByType<LevelSession>();
            bool locked = !RainbowPortableCraftKit.IsUnlocked(RainbowMagneticPuck.PortableId, session)
                && !RainbowPortableCraftKit.IsUnlocked(RainbowPortableIronSocket.Id, session);
            Vector3 origin = motor.transform.position + motor.transform.right * 5f;
            if (!Ground(origin, out var puckGround) || !Ground(origin + Vector3.forward * 3f, out var socketGround)
                || !Ground(origin + Vector3.forward * 3f + Vector3.right * 1.6f, out var reelGround))
            { done(false, "No clear ground for field circuit."); yield break; }
            PortableCraftRecord puckRecord = null, socketRecord = null, reelRecord = null;
            PortableCraftRecord restoredPuck = null, restoredSocket = null;
            try
            {
                puckRecord = kit.StagePlacementForAcceptance(RainbowMagneticPuck.PortableId, puckGround + Vector3.up * .32f);
                if (puckRecord == null) { done(false, "Puck spawn failed."); yield break; }
                var puck = kit.PlacementObjectAt(kit.PlacementCount - 1).GetComponent<RainbowMagneticPuck>();
                socketRecord = kit.StagePlacementForAcceptance(RainbowPortableIronSocket.Id, socketGround);
                if (socketRecord == null) { done(false, "Socket spawn failed."); yield break; }
                var socket = kit.PlacementObjectAt(kit.PlacementCount - 1).GetComponent<RainbowPortableIronSocket>();
                reelRecord = kit.StagePlacementForAcceptance(RainbowMagnetReel.Id, reelGround);
                if (reelRecord == null || puck == null || socket == null)
                { done(false, "Field components missing."); yield break; }
                if (!PlayerProgressSave.RecordPortableCraft(puckRecord)
                    || !PlayerProgressSave.RecordPortableCraft(socketRecord)
                    || !PlayerProgressSave.RecordPortableCraft(reelRecord))
                { done(false, "Could not save field circuit."); yield break; }
                Physics.SyncTransforms();
                float start = Time.time, real = Time.unscaledTime;
                while (!socket.IsPowered && Time.time - start < 8f && Time.unscaledTime - real < 60f)
                    yield return null;
                bool pulledAndDocked = socket.IsPowered && puck.Docked
                    && Vector3.Distance(puck.transform.position, socket.DockPosition) < .05f;
                bool released = socket.ReceiveWaterShot(socket.DockPosition, Vector3.back, 0f)
                    && !socket.IsPowered && !puck.Docked;
                start = Time.time; real = Time.unscaledTime;
                while (!socket.IsPowered && Time.time - start < 8f && Time.unscaledTime - real < 60f)
                    yield return null;
                bool redocked = socket.IsPowered && puck.Docked;
                // Allow any deferred position write to settle before reading disk.
                start = Time.time; real = Time.unscaledTime;
                while (Time.time - start < 1f && Time.unscaledTime - real < 20f) yield return null;
                var disk = PlayerProgressSave.Load();
                var savedPuck = disk.portableCrafts?.Find(r => r != null && r.id == RainbowMagneticPuck.PortableId);
                var savedSocket = disk.portableCrafts?.Find(r => r != null && r.id == RainbowPortableIronSocket.Id);
                bool saved = savedPuck != null && savedSocket != null
                    && Vector3.Distance(savedPuck.position, socket.DockPosition) < .1f;
                kit.ClearStagedPlacementForAcceptance(reelRecord); reelRecord = null;
                string stopReason = puck.MovementStopForDiagnostics;
                kit.ClearStagedPlacementForAcceptance(puckRecord);
                kit.ClearStagedPlacementForAcceptance(socketRecord);
                // Destroy and OnDisable complete at the end of the frame.
                yield return null;
                if (saved)
                {
                    restoredSocket = kit.StagePlacementForAcceptance(savedSocket.id, savedSocket.position, savedSocket.yaw);
                    var restored = restoredSocket != null
                        ? kit.PlacementObjectAt(kit.PlacementCount - 1).GetComponent<RainbowPortableIronSocket>() : null;
                    restoredPuck = kit.StagePlacementForAcceptance(savedPuck.id, savedPuck.position, savedPuck.yaw);
                    start = Time.time; real = Time.unscaledTime;
                    while (restored != null && !restored.IsPowered && Time.time - start < 2f
                        && Time.unscaledTime - real < 20f) yield return null;
                    bool restoredPowered = restored != null && restored.IsPowered;
                    done(locked && pulledAndDocked && released && redocked && restoredPowered,
                        $"locked={locked} docked={pulledAndDocked} released={released} redocked={redocked} " +
                        $"saved={saved} restoredPowered={restoredPowered}; stop={stopReason}.");
                }
                else done(false, $"locked={locked} docked={pulledAndDocked} released={released} redocked={redocked} saved={saved}; stop={stopReason}.");
            }
            finally
            {
                kit.ClearStagedPlacementForAcceptance(reelRecord);
                kit.ClearStagedPlacementForAcceptance(puckRecord);
                kit.ClearStagedPlacementForAcceptance(socketRecord);
                kit.ClearStagedPlacementForAcceptance(restoredPuck);
                kit.ClearStagedPlacementForAcceptance(restoredSocket);
                if (puckRecord != null) PlayerProgressSave.RemovePortableCraft(puckRecord);
                if (socketRecord != null) PlayerProgressSave.RemovePortableCraft(socketRecord);
                // The reel is staged in the isolated save as well.
                var savedReel = PlayerProgressSave.Current.portableCrafts?.Find(r => r != null && r.id == RainbowMagnetReel.Id);
                if (savedReel != null) PlayerProgressSave.RemovePortableCraft(savedReel);
            }
        }
    }
}
#endif
