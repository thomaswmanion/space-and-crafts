#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class SplatMotionStabilityProbe
    {
        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera, Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || motor == null || input == null || camera == null)
            { done(false, "Isolated session and player required."); yield break; }
            var driver = SplatMeshyAnimatorDriver.FindForPlayer(motor.transform);
            var rig = camera.GetComponentInParent<PlatformingCameraRig>();
            if (driver == null || rig == null)
            { done(false, "Missing animation driver or camera rig."); yield break; }
            if (!driver.IdleHeadBoundForDiagnostics) { done(false, "Active head transform missing."); yield break; }
            Quaternion previousHead = Quaternion.Euler(driver.IdleHeadEulerForDiagnostics);
            float maxHeadStep = 0f;
            int previousRate = Time.captureFramerate;
            Time.captureFramerate = 30;
            float maxIdleStep = 0f, maxArm = 0f, minArm = float.MaxValue;
            bool airborne = false, landed = false, moved = false;
            Vector3 start = motor.transform.position, previous = driver.transform.position - start;
            try
            {
                for (int frame = 0; frame < 120; frame++)
                {
                    if (frame == 0) input.DebugSetMove(Vector2.zero);
                    if (frame == 30) input.DebugSetMove(Vector2.up);
                    if (frame == 50) input.DebugPulseJump(false);
                    if (frame == 75) input.DebugSetMove(Vector2.zero);
                    yield return new WaitForEndOfFrame();
                    Vector3 pos = driver.transform.position - motor.transform.position;
                    float arm = rig.CameraArmDistanceForDiagnostics;
                    if (!Finite(pos.x) || !Finite(pos.y) || !Finite(pos.z) || !Finite(arm)
                        || !Finite(camera.transform.position.x) || !Finite(camera.transform.position.y) || !Finite(camera.transform.position.z))
                    { done(false, "Nonfinite visual or camera transform."); yield break; }
                    if (frame > 5 && frame < 25)
                    {
                        maxIdleStep = Mathf.Max(maxIdleStep, Vector3.Distance(pos, previous));
                        maxHeadStep = Mathf.Max(maxHeadStep, Quaternion.Angle(previousHead, Quaternion.Euler(driver.IdleHeadEulerForDiagnostics)));
                    }
                    previousHead = Quaternion.Euler(driver.IdleHeadEulerForDiagnostics);
                    previous = pos;
                    minArm = Mathf.Min(minArm, arm);
                    maxArm = Mathf.Max(maxArm, arm);
                    if (frame >= 30 && Vector3.Distance(start, motor.transform.position) > 1f) moved = true;
                    if (!motor.IsGrounded) airborne = true;
                    if (airborne && motor.IsGrounded) landed = true;
                }
                // Exercise deliberate forward travel, a turn, then braking.
                // These measure the active rig and lens response, not visual quality.
                float forwardLens = 0f, turnBank = 0f, brakePose = 0f;
                for (int frame = 0; frame < 100; frame++)
                {
                    if (frame == 0) input.DebugSetMove(Vector2.zero);
                    if (frame == 25) input.DebugSetMove(Vector2.up);
                    if (frame == 50) input.DebugSetMove(Vector2.right);
                    if (frame == 70) input.DebugSetMove(Vector2.left);
                    if (frame == 85) input.DebugSetMove(Vector2.zero);
                    yield return new WaitForEndOfFrame();
                    if (frame >= 35 && frame < 50 && motor.IsGrounded)
                        forwardLens = Mathf.Max(forwardLens, Vector3.Dot(
                            rig.LensAttentionOffsetForDiagnostics,
                            Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized));
                    if (frame >= 50 && frame < 85)
                        turnBank = Mathf.Max(turnBank, Mathf.Abs(driver.TurnBankForDiagnostics));
                    if (frame >= 85) brakePose = Mathf.Max(brakePose, driver.BrakePoseForDiagnostics);
                }
                float settledLens = rig.LensAttentionOffsetForDiagnostics.magnitude;
                float settledBrake = driver.BrakePoseForDiagnostics;
                bool ok = moved && airborne && landed && maxIdleStep < .25f && maxHeadStep < 8f && minArm > 0f && maxArm < 30f && forwardLens > .025f && turnBank > .25f && settledLens < .12f && brakePose > .01f && settledBrake < brakePose;
                done(ok, $"Motion moved={moved}, airborne={airborne}, landed={landed}, idle visual step={maxIdleStep:F3}m, head step={maxHeadStep:F2}deg, camera arm={minArm:F2}–{maxArm:F2}m, forward lens={forwardLens:F3}m, turn bank={turnBank:F2}deg, brake={brakePose:F3}/{settledBrake:F3}, settled lens={settledLens:F3}m. Visual feel unreviewed.");
            }
            finally { input.DebugClear(); Time.captureFramerate = previousRate; }
        }
        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
#endif
