#if UNITY_EDITOR
using System.Collections;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    /// <summary>Walk and use abilities at Lantern Basin without repositioning the player.</summary>
    public static class RainbowLanternRouteActions
    {
        private static Vector3 Flat(Vector3 v) => Vector3.ProjectOnPlane(v, Vector3.up);

        private static void Move(SplatInputReader input, Camera camera, Vector3 delta)
        {
            var direction = Flat(delta).normalized;
            var forward = Flat(camera.transform.forward).normalized;
            input.DebugSetMove(new Vector2(Vector3.Dot(direction, Vector3.Cross(Vector3.up, forward)),
                Vector3.Dot(direction, forward)));
        }

        private static IEnumerator Walk(SplatMotor motor, SplatInputReader input, Camera camera, Vector3 goal)
        {
            float end = Time.time + 25f;
            while (Flat(goal - motor.transform.position).magnitude > .65f && Time.time < end)
            {
                Move(input, camera, goal - motor.transform.position);
                yield return null;
            }
            input.DebugSetMove(Vector2.zero);
        }

        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera, RainbowExpanseQuests quests)
        {
            if (motor == null || input == null || camera == null || quests == null) yield break;
            try
            {
                for (int step = quests.RouteStage(3); step < 3; step++)
                {
                    var node = quests.RouteStation(3, step);
                    if (node == null) yield break;
                    var point = node.transform.position;
                    if (step == 0)
                    {
                        var skill = motor.GetComponent<SplatAbilityController>();
                        if (skill == null) yield break;
                        // Approach along the gate normal so Splat faces the barrier before activation.
                        // Crossing must happen while phase is active on both sides of the gate.
                        for (int attempt = 0; attempt < 3 && quests.RouteStage(3) == step; attempt++)
                        {
                            yield return Walk(motor, input, camera, point + Vector3.back * 3.8f);
                            if (Flat(point + Vector3.back * 3.8f - motor.transform.position).magnitude > 1.2f) yield break;
                            int activations = skill.PhaseActivationsForDiagnostics;
                            float until = Time.time + 6f, nextPulse = 0f;
                            while (quests.RouteStage(3) == step && Time.time < until)
                            {
                                var delta = point + Vector3.forward * 2f - motor.transform.position;
                                if (Flat(delta).magnitude < .55f) break;
                                float z = motor.transform.position.z - point.z;
                                Move(input, camera, delta);
                                if (!skill.IsPhased && z >= -1.65f && z < -.6f && Time.time >= nextPulse)
                                {
                                    input.DebugPulsePhase();
                                    nextPulse = Time.time + .15f;
                                }
                                yield return null;
                            }
                            input.DebugSetMove(Vector2.zero);
                            if (quests.RouteStage(3) == step)
                                Debug.LogWarning($"[LanternRoute] Phase attempt {attempt + 1}: " +
                                    $"activations {skill.PhaseActivationsForDiagnostics - activations}, " +
                                    $"position {motor.transform.position}, phased {skill.IsPhased}.");
                        }
                    }
                    else if (step == 1)
                    {
                        yield return Walk(motor, input, camera, point + Vector3.back * 1.5f);
                        if (Flat(point - motor.transform.position).magnitude > 3f) yield break;
                        float aimUntil = Time.time + 3f;
                        bool fired = false;
                        while (quests.RouteStage(3) == step && Time.time < aimUntil)
                        {
                            var ray = camera.ViewportPointToRay(new Vector3(.5f, .5f));
                            var target = point + Vector3.up * .85f;
                            var desired = (target - ray.origin).normalized;
                            var forward = ray.direction;
                            float yaw = Vector3.SignedAngle(Flat(forward), Flat(desired), Vector3.up);
                            float currentElevation = Mathf.Asin(Mathf.Clamp(forward.y, -1f, 1f)) * Mathf.Rad2Deg;
                            float desiredElevation = Mathf.Asin(Mathf.Clamp(desired.y, -1f, 1f)) * Mathf.Rad2Deg;
                            input.DebugSetLook(Vector2.ClampMagnitude(new Vector2(yaw, desiredElevation - currentElevation) / 25f, 1f));
                            if (!fired && Vector3.Dot(forward, desired) > .995f)
                            {
                                input.DebugPulseWaterGun();
                                fired = true;
                            }
                            yield return null;
                        }
                        input.DebugSetLook(Vector2.zero);
                        if (!fired) Debug.LogWarning("[LanternRoute] Water aim did not align.");
                    }
                    else
                    {
                        yield return Walk(motor, input, camera, point);
                        if (Flat(point - motor.transform.position).magnitude > 1f) yield break;
                        float grounded = Time.time + 2f;
                        while (!motor.IsGrounded && Time.time < grounded) yield return null;
                        input.DebugPulseJump();
                        float airborne = Time.time + 2f;
                        while (motor.IsGrounded && Time.time < airborne) yield return null;
                        input.DebugSetJumpHeld(false);
                        input.DebugSetMove(Vector2.down);
                        input.DebugPulseJump(false);
                        yield return null;
                        input.DebugSetMove(Vector2.zero);
                    }
                    float deadline = Time.time + 5f;
                    while (quests.RouteStage(3) == step && Time.time < deadline) yield return null;
                    if (quests.RouteStage(3) == step)
                    {
                        Debug.LogWarning($"[LanternRoute] Stage {step} did not advance at {motor.transform.position}.");
                        yield break;
                    }
                }
            }
            finally
            {
                input.DebugClear();
            }
        }
    }
}
#endif
