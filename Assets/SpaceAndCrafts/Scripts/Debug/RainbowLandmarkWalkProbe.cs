#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowLandmarkWalkProbe
    {
        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera, Action<bool, string> done)
        {
            var sculpture = UnityEngine.Object.FindAnyObjectByType<RainbowRibbonSculpture>();
            var signs = UnityEngine.Object.FindAnyObjectByType<RainbowJunctionSigns>();
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || motor == null || input == null
                || camera == null || sculpture == null || signs == null
                || sculpture.GetComponentsInChildren<MeshRenderer>().Length < 4
                || signs.GetComponent<MeshRenderer>() == null)
            { done(false, "Landmark or hub signs missing."); yield break; }
            var target = sculpture.transform.position;
            if (!Physics.Raycast(target + Vector3.up * 10f, Vector3.down, out var hit, 20f,
                    SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)
                || Mathf.Abs(hit.point.y - target.y) > 1.5f || hit.normal.y < .7f)
            { done(false, "Sculpture is not on supported ground."); yield break; }
            int previousRate = Time.captureFramerate;
            Time.captureFramerate = 30;
            int samples = 0, supported = 0;
            float deadline = Time.time + 80f;
            float lastProgress = Time.time;
            var progress = motor.transform.position;
            try
            {
                while (Time.time < deadline)
                {
                    var position = motor.transform.position;
                    var delta = Vector3.ProjectOnPlane(target - position, Vector3.up);
                    if (delta.magnitude < 3f) break;
                    if (Vector3.Distance(position, progress) > .5f)
                    { progress = position; lastProgress = Time.time; }
                    if (Time.time - lastProgress > 6f) break;
                    Vector3 steer = target;
                    if (RainbowTrailNavigator.TryGetSteeringPoint(position, target, out var next)) steer = next;
                    var dir = Vector3.ProjectOnPlane(steer - position, Vector3.up).normalized;
                    var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                    input.DebugSetMove(new Vector2(Vector3.Dot(dir, Vector3.Cross(Vector3.up, forward)), Vector3.Dot(dir, forward)));
                    yield return null;
                    samples++;
                    if (motor.IsGrounded && motor.WalkableSupportUnderCapsuleForDiagnostics) supported++;
                }
                float remaining = Vector3.ProjectOnPlane(target - motor.transform.position, Vector3.up).magnitude;
                done(remaining < 3f && samples > 0 && supported >= samples * .8f,
                    $"Ribbon landmark remaining={remaining:F1}m, support={supported}/{samples}, signs present=True. Guided live motor.");
            }
            finally { input.DebugClear(); Time.captureFramerate = previousRate; }
        }
    }
}
#endif
