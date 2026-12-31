#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowMagnetGardenProbe
    {
        private static void Stage(SplatMotor motor, Vector3 p)
        {
            var controller = motor.GetComponent<CharacterController>();
            if (Physics.Raycast(p + Vector3.up * 15f, Vector3.down, out var hit, 40f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
                p.y = hit.point.y + .12f;
            controller.enabled = false;
            motor.transform.position = p;
            controller.enabled = true;
            motor.HardResetState();
            Physics.SyncTransforms();
        }

        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera, Action<bool,string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || motor == null || input == null || camera == null)
            { done(false, "Isolated player required."); yield break; }
            var kit = UnityEngine.Object.FindAnyObjectByType<RainbowPortableCraftKit>();
            var garden = UnityEngine.Object.FindAnyObjectByType<RainbowMagnetGarden>();
            var workshop = UnityEngine.Object.FindAnyObjectByType<RainbowMaterialWorkshop>();
            if (kit == null || garden == null || workshop == null || garden.IsComplete || kit.PlacementCount != 0)
            { done(false, "Fresh garden and kit required."); yield break; }
            try
            {
                for (int i = 0; i < workshop.MaterialNodeCount; i++) workshop.MaterialNode(i).Interact(motor.gameObject);
                RainbowMaterialRecipePad pad = null;
                for (int i = 0; i < workshop.RecipeCount; i++)
                    if (workshop.Recipe(i).RecipeId == "rainbow_magnet_reel") pad = workshop.Recipe(i);
                if (pad == null) { done(false, "Magnet recipe missing."); yield break; }
                if (!pad.Built)
                {
                    var table = UnityEngine.Object.FindAnyObjectByType<RainbowCombinationTable>();
                    if (table == null) { done(false, "Combination table missing."); yield break; }
                    Stage(motor, table.transform.position + Vector3.back * .7f);
                    table.Interact(motor.gameObject);
                    if (!table.IsOpen) { done(false, "Combination table did not open."); yield break; }
                    table.Select(2); // Spring Coil
                    table.Select(4); // Iron Pebble
                    table.Test();
                    float end = Time.unscaledTime + 10f;
                    while (!pad.Built && Time.unscaledTime < end) yield return null;
                    if (!pad.Built) { done(false, "Coil and iron did not assemble the reel."); yield break; }
                }
                for (int i = 0; i < 3; i++)
                {
                    Vector3 socket = garden.SocketPosition(i);
                    Vector3 desired = socket + Vector3.right * 1.6f;
                    Vector3 forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                    Stage(motor, desired - forward * 3.5f);
                    yield return null; yield return null;
                    if (!kit.BeginPlacement("rainbow_magnet_reel")) { done(false, "Placement rejected."); yield break; }
                    yield return null; yield return null;
                    for (int n = 0; n < 4 && (!kit.PreviewValid || Vector3.Distance(kit.PreviewPosition, desired) > 1f); n++)
                    {
                        Vector3 delta = desired - kit.PreviewPosition;
                        delta.y = 0;
                        Stage(motor, motor.transform.position + delta);
                        yield return null; yield return null;
                    }
                    if (!kit.PreviewValid || Vector3.Distance(kit.PreviewPosition, desired) > 1f)
                    { done(false, "Preview outside socket range."); yield break; }
                    input.DebugPulseInteract();
                    yield return null; yield return null;
                    input.DebugClear();
                    if (kit.IsPlacing || kit.PlacementCount != i + 1) { done(false, "Live placement failed."); yield break; }
                    float deadline = Time.time + 12f;
                    while (Time.time < deadline && Vector3.Distance(garden.Puck(i).transform.position, socket) > .6f)
                        yield return null;
                }
                float finish = Time.time + 3f;
                while (!garden.IsComplete && Time.time < finish) yield return null;
                var disk = PlayerProgressSave.Load();
                bool saved = disk.claimedWonderIds != null && disk.claimedWonderIds.Contains(RainbowMagnetGarden.RewardId);
                bool placements = disk.portableCrafts != null && disk.portableCrafts.FindAll(r => r != null && r.id == "rainbow_magnet_reel").Count == 3;
                string distances = "";
                for (int i = 0; i < RainbowMagnetGarden.PuckCount; i++)
                    distances += $" puck{i}={Vector3.Distance(garden.Puck(i).transform.position, garden.SocketPosition(i)):F2}m/docked={garden.Puck(i).Docked}/stop={garden.Puck(i).MovementStopForDiagnostics}";
                done(garden.IsComplete && saved && placements, $"Garden complete={garden.IsComplete}, saved={saved}, three placements={placements}.{distances} Staged approach.");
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
