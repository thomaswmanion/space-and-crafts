#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    // Walk the bridge center without jumping or teleporting across the seam.
    public static class RainbowCastleBridgeWalkProbe
    {
        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera,
            Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || motor == null || input == null || camera == null)
            { done(false, "Isolated session and player required."); yield break; }
            var controller = motor.GetComponent<CharacterController>();
            if (controller == null) { done(false, "Character controller missing."); yield break; }
            var bridge = GameObject.Find("World1_CraftArchBridge");
            if (bridge == null) { done(false, "Castle bridge missing."); yield break; }
            var center = bridge.transform.position;
            var forward = Vector3.ProjectOnPlane(bridge.transform.forward, Vector3.up).normalized;
            var right = Vector3.Cross(Vector3.up, forward);
            var samples = new System.Text.StringBuilder();
            int overlaps = 0, missingGround = 0;
            foreach (float lane in new[] { 0f, -1.5f, 1.5f })
            for (int z = -5; z <= 5; z++)
            {
                var point = center + forward * z + right * lane;
                if (!Physics.Raycast(point + Vector3.up * 40f, Vector3.down, out var floor, 80f,
                        motor.GroundSupportMask, QueryTriggerInteraction.Ignore))
                { missingGround++; continue; }
                // Inset the capsule above the surface to exclude ordinary floor contact.
                float radius = Mathf.Max(.05f, controller.radius - controller.skinWidth);
                var bottom = floor.point + Vector3.up * (radius + controller.skinWidth + .03f);
                var top = bottom + Vector3.up * Mathf.Max(0f, controller.height - radius * 2f);
                foreach (var hit in Physics.OverlapCapsule(bottom, top, radius, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hit.transform == motor.transform || hit.transform.IsChildOf(motor.transform)) continue;
                    overlaps++;
                    if (overlaps <= 12)
                        samples.Append($" lane={lane} z={z} collider={hit.name} floor={floor.point:F2} normal={floor.normal:F2};");
                }
            }
            string sampling = $"Ground samples missing={missingGround}, capsule overlaps={overlaps}.{samples}";
            int oldRate = Time.captureFramerate;
            Time.captureFramerate = 30;
            try
            {
                foreach (float lane in new[] { 0f, -1.5f, 1.5f, -3f })
                {
                    var start = center - forward * 7f + right * lane;
                    var goal = center + forward * 7f + right * lane;
                    start.y += 40f;
                    if (!Physics.Raycast(start, Vector3.down, out var ground, 80f,
                            motor.GroundSupportMask, QueryTriggerInteraction.Ignore))
                    { done(false, $"Bridge approach ground missing, lane {lane}. {sampling}"); yield break; }
                    controller.enabled = false;
                    motor.transform.position = ground.point + Vector3.up * .12f;
                    controller.enabled = true;
                    motor.HardResetState();
                    Physics.SyncTransforms();
                    yield return null;
                    float deadline = Time.time + 12f;
                    bool crossed = false;
                    while (Time.time < deadline)
                    {
                        var p = motor.transform.position;
                        if (Vector3.Dot(p - goal, forward) >= 0f) { crossed = true; break; }
                        if (p.y < center.y - 8f) break;
                        var desired = Vector3.ProjectOnPlane(goal - p, Vector3.up).normalized;
                        var view = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                        input.DebugSetMove(new Vector2(Vector3.Dot(desired, Vector3.Cross(Vector3.up, view)),
                            Vector3.Dot(desired, view)));
                        yield return null;
                    }
                    if (!crossed)
                    {
                        var p = motor.transform.position;
                        bool blocked = Physics.SphereCast(p + Vector3.up * .55f, .25f, forward,
                            out var hit, 1.5f, ~0, QueryTriggerInteraction.Ignore);
                        done(false, $"Bridge lane {lane} stalled at {p:F2}, grounded={motor.IsGrounded}, " +
                            $"ahead={(blocked ? hit.collider.name : "none")}, normal={(blocked ? hit.normal : Vector3.zero):F2}. {sampling}");
                        yield break;
                    }
                    input.DebugClear();
                }
                done(true, "Bridge walked in four lanes without jumping. Starts staged. " + sampling);
            }
            finally { input.DebugClear(); Time.captureFramerate = oldRate; }
        }
    }
}
#endif
