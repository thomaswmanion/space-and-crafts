#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using UnityEngine;
namespace SpaceAndCrafts.Debugging
{
    public static class SplatTraversalPresentationProbe
    {
        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera, Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || motor == null || input == null || camera == null)
            { done(false, "Isolated player required."); yield break; }
            var driver = SplatMeshyAnimatorDriver.FindForPlayer(motor.transform);
            var rig = camera.GetComponentInParent<PlatformingCameraRig>();
            var collision = camera.GetComponentInParent<CameraCollision>();
            if (driver == null || rig == null || collision == null)
            { done(false, "Active driver and camera collision required."); yield break; }
            SpaceAndCrafts.UI.ArrivalStarMesh stars = null;
            GameObject foothills = null;
            for (int frame = 0; frame < 180; frame++)
            {
                stars = UnityEngine.Object.FindAnyObjectByType<SpaceAndCrafts.UI.ArrivalStarMesh>();
                foothills = GameObject.Find("Rainbow outer foothills");
                if (stars != null && stars.GetComponent<MeshFilter>() != null && foothills != null) break;
                yield return null;
            }
            var starFilter = stars != null ? stars.GetComponent<MeshFilter>() : null;
            var starRenderer = stars != null ? stars.GetComponent<MeshRenderer>() : null;
            var hillFilter = foothills != null ? foothills.GetComponent<MeshFilter>() : null;
            var eastHills = GameObject.Find("Rainbow east foothills");
            var eastFilter = eastHills != null ? eastHills.GetComponent<MeshFilter>() : null;
            var bodyShader = Resources.Load<Shader>("Rendering/ArrivalCelestialBody");
            if (starFilter == null || starFilter.sharedMesh == null || starFilter.sharedMesh.vertexCount < 26000
                || starRenderer == null || starRenderer.sharedMaterial == null
                || !starRenderer.sharedMaterial.shader.isSupported || bodyShader == null || !bodyShader.isSupported
                || hillFilter == null || hillFilter.sharedMesh == null || hillFilter.sharedMesh.vertexCount < 100
                || foothills.GetComponent<Collider>() != null || eastFilter == null
                || eastFilter.sharedMesh == null || eastHills.GetComponent<Collider>() != null)
            {
                done(false, $"Sky mesh={starFilter != null && starFilter.sharedMesh != null}, renderer={starRenderer != null}, "
                    + $"body shader={bodyShader != null && bodyShader.isSupported}, foothills={foothills != null}, "
                    + $"hill mesh={hillFilter != null && hillFilter.sharedMesh != null}, collider={foothills != null && foothills.GetComponent<Collider>() != null}.");
                yield break;
            }
            int starVertices = starFilter.sharedMesh.vertexCount;
            int hillVertices = hillFilter.sharedMesh.vertexCount + eastFilter.sharedMesh.vertexCount;
            int rate = Time.captureFramerate;
            Time.captureFramerate = 30;
            bool airborne = false, landed = false, moved = false;
            float minArm = float.MaxValue, maxArm = 0f, maxBank = 0f, maxPitch = 0f, maxLanding = 0f;
            float lastArm = 0f, maxArmStep = 0f;
            int safeFrames = 0;
            var shadow = motor.GetComponent<PlayerLandingShadow>();
            int shadowFrames = 0, airborneShadowFrames = 0;
            float maxShadowError = 0f;
            float idleBank = 0f, idlePitch = 0f, idleLanding = 0f, maxAccelerationPose = 0f, idleAccelerationPose = 0f;
            float handDrop = 0f;
            bool idlePoseBound = driver.IdleLeftArmBoundForDiagnostics && driver.IdleRightArmBoundForDiagnostics;
            GameObject blocker = null;
            Vector3 start = motor.transform.position;
            try
            {
                for (int frame = 0; frame < 180; frame++)
                {
                    if (frame == 0) input.DebugSetMove(Vector2.zero);
                    if (frame == 15) input.DebugSetMove(Vector2.up);
                    if (frame == 35) input.DebugPulseJump(false);
                    if (frame == 65) input.DebugSetMove(Vector2.down);
                    if (frame == 90) input.DebugSetMove(Vector2.zero);
                    yield return new WaitForEndOfFrame();
                    if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.CaptureTraversalFrames", false)
                        && (frame == 40 || frame == 65 || frame == 72 || frame == 165))
                    {
                        System.IO.Directory.CreateDirectory("Temp/TraversalPresentation");
                        ScreenCapture.CaptureScreenshot($"Temp/TraversalPresentation/frame-{frame}.png");
                    }
                    float arm = rig.CameraArmDistanceForDiagnostics;
                    Vector3 pos = camera.transform.position;
                    if (!Finite(arm) || !Finite(pos.x) || !Finite(pos.y) || !Finite(pos.z) || arm <= 0f || arm > 30f)
                    { done(false, "Invalid camera pose."); yield break; }
                    minArm = Mathf.Min(minArm, arm);
                    maxArm = Mathf.Max(maxArm, arm);
                    if (frame > 0) maxArmStep = Mathf.Max(maxArmStep, Mathf.Abs(arm - lastArm));
                    lastArm = arm;
                    moved |= Vector3.Distance(start, motor.transform.position) > 1f;
                    airborne |= !motor.IsGrounded;
                    landed |= airborne && motor.IsGrounded;
                    maxAccelerationPose = Mathf.Max(maxAccelerationPose, driver.AccelerationPoseForDiagnostics);
                    maxBank = Mathf.Max(maxBank, Mathf.Abs(driver.TurnBankForDiagnostics));
                    maxPitch = Mathf.Max(maxPitch, Mathf.Abs(driver.TravelPitchForDiagnostics));
                    maxLanding = Mathf.Max(maxLanding, driver.LandingPoseStrengthForDiagnostics);
                    if (shadow != null && shadow.IsVisibleForDiagnostics
                        && Physics.Raycast(motor.transform.position + Vector3.up * .2f, Vector3.down,
                            out var ground, 60f, motor.GroundSupportMask, QueryTriggerInteraction.Ignore))
                    {
                        float error = Vector3.Distance(shadow.GroundPointForDiagnostics, ground.point);
                        maxShadowError = Mathf.Max(maxShadowError, error);
                        shadowFrames++;
                        if (!motor.IsGrounded) airborneShadowFrames++;
                    }
                    if (frame >= 150)
                    {
                        idleAccelerationPose = Mathf.Max(idleAccelerationPose, driver.AccelerationPoseForDiagnostics);
                        idleBank = Mathf.Max(idleBank, Mathf.Abs(driver.TurnBankForDiagnostics));
                        idlePitch = Mathf.Max(idlePitch, Mathf.Abs(driver.TravelPitchForDiagnostics));
                        idleLanding = Mathf.Max(idleLanding, driver.LandingPoseStrengthForDiagnostics);
                        if (idlePoseBound)
                            handDrop = Mathf.Min(driver.LeftIdleArmDownForDiagnostics, driver.RightIdleArmDownForDiagnostics);
                    }
                    if (collision.IsRecoveryPoseSafe(collision.ResolveArmOriginForDiagnostics, pos, rig.FocusPointForDiagnostics)) safeFrames++;
                }
                if (!(maxAccelerationPose > .05f && idleAccelerationPose < .01f && moved && airborne && landed && maxLanding > 0f && maxBank > 0f && safeFrames > 0 && idlePoseBound && handDrop > .25f && idleBank < 1f && idlePitch < 1f && idleLanding < .1f && shadowFrames > 0 && airborneShadowFrames > 0 && maxShadowError < .1f))
                { done(false, $"Motion failed acceleration={maxAccelerationPose:F2}/idle={idleAccelerationPose:F3}, moved={moved}, airborne={airborne}, landed={landed}, landing={maxLanding:F2}, bank={maxBank:F2}, safe={safeFrames}, idleBound={idlePoseBound}, armDown={handDrop:F3}, idleBank={idleBank:F2}, idlePitch={idlePitch:F2}, idleLanding={idleLanding:F2}, shadow={shadowFrames}/{airborneShadowFrames}, shadowError={maxShadowError:F3}."); yield break; }
                input.DebugSetMove(Vector2.zero);
                for (int i = 0; i < 20; i++) yield return new WaitForEndOfFrame();
                Vector3 origin = collision.ResolveArmOriginForDiagnostics;
                Vector3 armVector = camera.transform.position - origin;
                if (armVector.magnitude < 3f) { done(false, "Clear orbit too short."); yield break; }
                int mask = collision.CollisionMaskForDiagnostics;
                int layer = -1;
                for (int i = 0; i < 31; i++) if ((mask & (1 << i)) != 0) { layer = i; break; }
                if (layer < 0) { done(false, "No solid collision layer."); yield break; }
                float clearArm = rig.CameraArmDistanceForDiagnostics;
                blocker = new GameObject("Temporary camera probe blocker");
                blocker.layer = layer;
                blocker.transform.position = origin + armVector * .58f;
                blocker.transform.rotation = Quaternion.LookRotation(armVector.normalized, Vector3.up);
                var box = blocker.AddComponent<BoxCollider>();
                box.size = new Vector3(3f, 3f, .35f);
                Physics.SyncTransforms();
                bool detected = false, displaced = false;
                for (int i = 0; i < 45; i++)
                {
                    yield return new WaitForEndOfFrame();
                    detected |= collision.LastResolveBlockingColliderForDiagnostics == box
                        || collision.LastFinalBlockingColliderForDiagnostics == box
                        || collision.LastAlternateOrbitBlockerNameForDiagnostics == blocker.name;
                    displaced |= Vector3.Distance(camera.transform.position, origin + armVector) > .3f;
                }
                blocker.SetActive(false);
                UnityEngine.Object.Destroy(blocker);
                blocker = null;
                Physics.SyncTransforms();
                for (int i = 0; i < 90; i++) yield return new WaitForEndOfFrame();
                float recoveredArm = rig.CameraArmDistanceForDiagnostics;
                bool recovered = Mathf.Abs(recoveredArm - clearArm) < 1f
                    && collision.IsRecoveryPoseSafe(collision.ResolveArmOriginForDiagnostics, camera.transform.position, rig.FocusPointForDiagnostics);
                done(detected && displaced && recovered, $"Acceleration={maxAccelerationPose:F2}, idle={idleAccelerationPose:F3}. Sky vertices={starVertices}, foothill vertices={hillVertices}. Landing={maxLanding:F2}, bank={maxBank:F2}, pitch={maxPitch:F2}, arm={minArm:F2}-{maxArm:F2}m, step={maxArmStep:F2}m, safe={safeFrames}/180, blocker={detected}, displaced={displaced}, recovered={recovered} ({clearArm:F2}-{recoveredArm:F2}m). Shadow frames={shadowFrames}, airborne={airborneShadowFrames}, alignment error={maxShadowError:F3}m. Idle arm down={handDrop:F3}, recovered bank={idleBank:F2}, pitch={idlePitch:F2}, landing={idleLanding:F2}. Visual feel unreviewed.");
            }
            finally { if (blocker != null) { blocker.SetActive(false); UnityEngine.Object.Destroy(blocker); } input.DebugClear(); Time.captureFramerate = rate; }
        }
        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
#endif
