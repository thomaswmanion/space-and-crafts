#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    /// <summary>Staged approaches followed by production movement and ability inputs.</summary>
    public static class RainbowRegionalQuestProbe
    {
        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera,
            Action<bool, string> done)
        {
            var quests = UnityEngine.Object.FindAnyObjectByType<RainbowExpanseQuests>();
            var controller = motor != null ? motor.GetComponent<CharacterController>() : null;
            if (quests == null || motor == null || input == null || camera == null || controller == null)
            { done(false, "Missing quest or player."); yield break; }
            int previousRate = Time.captureFramerate;
            // Keep simulation steps representative on slow Editor rendering.
            Time.captureFramerate = 30;
            try
            {
                for (int route = 0; route < quests.RouteCount; route++)
                for (int step = 0; step < 3; step++)
                {
                    if (quests.RouteStage(route) > step) continue;
                    var node = quests.RouteStation(route, step);
                    if (node == null) { done(false, "Missing station."); yield break; }
                    var point = node.transform.position;
                    bool phase = route == 3 && step == 0;
                    bool water = (route == 1 && step == 0) || (route == 2 && step < 2) || (route == 3 && step == 1);
                    bool fit = (route == 0 && step == 1) || (route == 1 && step == 1) || (route == 2 && step == 2);
                    bool pound = (route == 0 && step == 2) || (route == 3 && step == 2);
                    // Only the long-distance approach is staged. The actions use the live motor.
                    var start = point + Vector3.back * 3.8f;
                    if (Physics.Raycast(start + Vector3.up * 20f, Vector3.down, out var ground, 40f,
                            SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
                        start.y = ground.point.y + .25f;
                    controller.enabled = false;
                    motor.transform.position = start;
                    controller.enabled = true;
                    motor.HardResetState();
                    yield return new WaitForSeconds(.25f);
                    var approach = phase || water || fit ? point + Vector3.back * 1.5f : point;
                    yield return Walk(motor, input, camera, approach);
                    if (Horizontal(motor.transform.position, approach) > 1.2f)
                    { done(false, $"Approach {route}/{step} blocked."); yield break; }
                    if (quests.RouteStage(route) == step)
                    {
                        if (fit)
                        {
                            node.Interact(motor.gameObject);
                            yield return new WaitForSeconds(.2f);
                            yield return Walk(motor, input, camera, point + Vector3.back * 4.6f);
                            yield return Walk(motor, input, camera, point + Vector3.forward * 4.3f);
                        }
                        else if (phase)
                        {
                            input.DebugPulsePhase();
                            yield return null;
                            yield return Walk(motor, input, camera, point + Vector3.forward * 1.4f);
                        }
                        else if (pound)
                        {
                            float groundedUntil = Time.time + 2f;
                            while (!motor.IsGrounded && Time.time < groundedUntil) yield return null;
                            int pounds = motor.GroundPoundStartCountForDiagnostics;
                            input.DebugPulseJump();
                            float until = Time.time + 2f;
                            while (motor.IsGrounded && Time.time < until) yield return null;
                            input.DebugSetJumpHeld(false);
                            input.DebugSetMove(Vector2.down);
                            input.DebugPulseJump(false);
                            yield return null;
                            input.DebugSetMove(Vector2.zero);
                            if (motor.GroundPoundStartCountForDiagnostics == pounds)
                                Debug.LogWarning($"[RegionalQuests] Pound input not accepted at {route}/{step}.");
                        }
                        else if (water)
                        {
                            var rig = UnityEngine.Object.FindAnyObjectByType<PlatformingCameraRig>();
                            bool enabled = rig != null && rig.enabled;
                            var position = camera.transform.position;
                            var rotation = camera.transform.rotation;
                            if (enabled) rig.enabled = false;
                            try
                            {
                                camera.transform.position = point + Vector3.up * 1.7f + Vector3.back * 4f;
                                camera.transform.rotation = Quaternion.LookRotation(point + Vector3.up * .85f - camera.transform.position);
                                input.DebugPulseWaterGun();
                                float until = Time.time + 1f;
                                while (quests.RouteStage(route) == step && Time.time < until) yield return null;
                            }
                            finally
                            {
                                camera.transform.SetPositionAndRotation(position, rotation);
                                if (enabled && rig != null) rig.enabled = true;
                            }
                        }
                    }
                    float deadline = Time.time + 5f;
                    while (quests.RouteStage(route) <= step && Time.time < deadline) yield return null;
                    input.DebugSetMove(Vector2.zero);
                    if (quests.RouteStage(route) <= step)
                    { done(false, $"Route {route} step {step} did not advance."); yield break; }
                }
                done(true, "Four routes completed with motor movement, fitted crafts, phase, pound and camera-aimed water. Long approaches staged.");
            }
            finally
            {
                input.DebugClear();
                Time.captureFramerate = previousRate;
            }
        }

        private static float Horizontal(Vector3 a, Vector3 b)
            => Vector3.ProjectOnPlane(a - b, Vector3.up).magnitude;

        private static IEnumerator Walk(SplatMotor motor, SplatInputReader input, Camera camera, Vector3 point)
        {
            float deadline = Time.time + 12f;
            while (Time.time < deadline && Horizontal(motor.transform.position, point) > .65f)
            {
                var dir = Vector3.ProjectOnPlane(point - motor.transform.position, Vector3.up).normalized;
                var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                var right = Vector3.Cross(Vector3.up, forward);
                input.DebugSetMove(new Vector2(Vector3.Dot(dir, right), Vector3.Dot(dir, forward)));
                yield return null;
            }
            input.DebugSetMove(Vector2.zero);
        }
    }
}
#endif
