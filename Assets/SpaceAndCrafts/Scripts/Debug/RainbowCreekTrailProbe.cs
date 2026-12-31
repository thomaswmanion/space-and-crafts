#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowCreekTrailProbe
    {
        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera, Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || motor == null || input == null || camera == null
                || UnityEngine.Object.FindAnyObjectByType<RainbowCreekTrail>() == null
                || UnityEngine.Object.FindAnyObjectByType<RainbowPortableCrossing>() == null)
            { done(false, "Isolated player, creek and trail required."); yield break; }
            var controller = motor.GetComponent<CharacterController>();
            if (controller == null) { done(false, "Missing character controller."); yield break; }
            float length = Vector2.Distance(RainbowCreekTrail.TrailPoint(0), RainbowCreekTrail.TrailPoint(1));
            for (int i = 0; i <= 40; i++)
                if (!RainbowCreekTrail.TryGround(RainbowCreekTrail.TrailPoint(i / 40f), out _))
                { done(false, $"Creek trail ground missing at sample {i}."); yield break; }
            if (!RainbowCreekTrail.TryGround(RainbowCreekTrail.TrailPoint(0), out var start))
            { done(false, "Missing starting ground."); yield break; }
            int oldRate = Time.captureFramerate;
            Time.captureFramerate = 30;
            try
            {
                controller.enabled = false;
                motor.transform.position = start + Vector3.up * .15f;
                controller.enabled = true;
                motor.HardResetState();
                Physics.SyncTransforms();
                yield return null;
                var goal = UnityEngine.Object.FindAnyObjectByType<RainbowPortableCrossing>().TargetPosition;
                float deadline = Time.time + Mathf.Max(30f, length * 1.5f);
                var previous = motor.transform.position;
                float walked = 0;
                while (Time.time < deadline)
                {
                    var position = motor.transform.position;
                    walked += Vector3.ProjectOnPlane(position - previous, Vector3.up).magnitude;
                    previous = position;
                    if (Vector3.ProjectOnPlane(goal - position, Vector3.up).magnitude < 2f)
                    {
                        done(true, $"Creek trail: 41 grounded samples; atlas steering walked {walked:F1}m to crossing. Start staged; readability unreviewed.");
                        yield break;
                    }
                    if (!RainbowTrailNavigator.TryGetSteeringPoint(position, goal, out var steering))
                    { done(false, "Atlas could not route to creek."); yield break; }
                    var dir = Vector3.ProjectOnPlane(steering - position, Vector3.up).normalized;
                    var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                    input.DebugSetMove(new Vector2(Vector3.Dot(dir, Vector3.Cross(Vector3.up, forward)), Vector3.Dot(dir, forward)));
                    yield return null;
                }
                done(false, $"Creek atlas route blocked after {walked:F1}m.");
            }
            finally { input.DebugClear(); Time.captureFramerate = oldRate; }
        }
    }
}
#endif
