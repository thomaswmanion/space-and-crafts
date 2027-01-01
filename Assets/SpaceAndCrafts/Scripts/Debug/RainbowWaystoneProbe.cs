#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    /// <summary>Isolated-save check of physical interaction and safe return. Approaches are staged.</summary>
    public static class RainbowWaystoneProbe
    {
        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { done(false, "Isolated save required."); yield break; }
            var stones = UnityEngine.Object.FindAnyObjectByType<RainbowWaystones>();
            var controller = motor != null ? motor.GetComponent<CharacterController>() : null;
            if (stones == null || motor == null || input == null || controller == null)
            { done(false, "Missing waystones or player."); yield break; }
            for (int i = 0; i < RainbowWaystones.Count; i++)
            {
                if (!stones.TryGetStonePosition(i, out var point) || !float.IsFinite(point.x)
                    || !float.IsFinite(point.y) || !float.IsFinite(point.z))
                { done(false, "A regional waystone is missing: " + i); yield break; }
            }
            int rate = Time.captureFramerate;
            Time.captureFramerate = 30;
            try
            {
                for (int i = 0; i < 2; i++)
                {
                    var stone = stones.StoneForDiagnostics(i);
                    if (stone == null) { done(false, "Missing stone."); yield break; }
                    var pos = stone.position + Vector3.back * 1.5f;
                    if (!Physics.Raycast(pos + Vector3.up * 10, Vector3.down, out var hit, 25,
                        SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
                    { done(false, "No approach ground."); yield break; }
                    float bottom = (controller.center.y - controller.height * .5f) * motor.transform.lossyScale.y;
                    controller.enabled = false;
                    motor.transform.position = hit.point + Vector3.up * (-bottom + controller.skinWidth + .1f);
                    controller.enabled = true;
                    motor.HardResetState();
                    Physics.SyncTransforms();
                    yield return null;
                    yield return null;
                    if (!PlayerProgressSave.HasRainbowWaystone("rainbow_waystone_" + i))
                    {
                        input.DebugPulseInteract();
                        yield return null;
                        yield return null;
                    }
                    if (!PlayerProgressSave.HasRainbowWaystone("rainbow_waystone_" + i))
                    { done(false, "Physical activation failed at stone " + i); yield break; }
                }
                input.DebugPulseInteract();
                yield return null;
                yield return null;
                if (!stones.IsOpenForDiagnostics)
                { done(false, "Travel menu did not open."); yield break; }
                if (stones.TravelForDiagnostics(-1) || stones.TravelForDiagnostics(999)
                    || stones.TravelForDiagnostics(2) || !stones.IsOpenForDiagnostics)
                { done(false, "Invalid or locked destination was not rejected."); yield break; }
                var target = stones.StoneForDiagnostics(0).position;
                if (!stones.TravelForDiagnostics(0))
                { done(false, "Safe return failed."); yield break; }
                yield return null;
                yield return null;
                float distance = Vector3.ProjectOnPlane(motor.transform.position - target, Vector3.up).magnitude;
                if (distance < 2f || distance > 5f || stones.IsOpenForDiagnostics || !motor.enabled
                    || !controller.enabled || Time.timeScale <= 0f || Camera.main == null
                    || Vector3.Distance(Camera.main.transform.position, motor.transform.position) > 20f)
                { done(false, "Return landing or control restoration failed."); yield break; }
                // Load reads the active isolated file and replaces Current's cache.
                // Waystones consult Current directly, so no scene reload is required.
                var before = PlayerProgressSave.Current;
                var loaded = PlayerProgressSave.Load();
                if (ReferenceEquals(before, loaded)
                    || !PlayerProgressSave.HasRainbowWaystone("rainbow_waystone_0")
                    || !PlayerProgressSave.HasRainbowWaystone("rainbow_waystone_1")
                    || loaded.rainbowWaystoneIds == null)
                { done(false, "Waystone activation IDs did not survive isolated disk reload."); yield break; }
                done(true, "Two physical activations, invalid/locked rejection, travel menu, clear-ground return, camera/control availability and isolated save reload passed. Approaches staged; scene retained.");
            }
            finally
            {
                stones.CloseForDiagnostics();
                input.DebugClear();
                Time.captureFramerate = rate;
            }
        }
    }
}
#endif
