#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace SpaceAndCrafts.DebugTools
{
    /// <summary>
    /// Development-only camera trace from the authored Gulch landing to Rattle's approach.
    /// Attach only from an isolated Arrival Play Mode session; it does not tune the camera.
    /// </summary>
    public sealed class ArrivalRattleCameraApproachProbe : MonoBehaviour
    {
        private const float ArrivalRadius = 1.1f;
        private const float TimeoutSeconds = 36f;
        private const float MinimumReadableArmFraction = 0.72f;

        private Keyboard _keyboard;
        private readonly List<string> _samples = new(512);
        private bool _finished;

        private IEnumerator Start()
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                Finish(false, "Refused: start the existing Preview Arrival (Isolated Save) Play Mode first.");
                yield break;
            }

            var motor = FindAnyObjectByType<SplatMotor>();
            var input = motor != null ? motor.GetComponent<SplatInputReader>() : null;
            var controller = motor != null ? motor.GetComponent<CharacterController>() : null;
            var camera = Camera.main;
            var rig = FindAnyObjectByType<PlatformingCameraRig>();
            var collision = FindAnyObjectByType<CameraCollision>();
            var boss = FindAnyObjectByType<ScrapStormSentinel>();
            var landing = GameObject.Find("ART_Checkpoint_GulchFar");
            if (motor == null || input == null || controller == null || camera == null
                || rig == null || collision == null || boss == null || landing == null)
            {
                Finish(false, $"Missing required route/camera object: motor={motor != null}, input={input != null}, "
                    + $"controller={controller != null}, camera={camera != null}, rig={rig != null}, "
                    + $"collision={collision != null}, boss={boss != null}, landing={landing != null}.");
                yield break;
            }

            // Freeze boss logic so its slam does not displace the route probe. The
            // authored body and surrounding geometry remain in place as camera blockers.
            var bossWasEnabled = boss.enabled;
            boss.enabled = false;
            input.DebugClear();

            var routeToBoss = boss.transform.position - landing.transform.position;
            routeToBoss.y = 0f;
            routeToBoss = routeToBoss.sqrMagnitude > 0.001f ? routeToBoss.normalized : Vector3.forward;
            // Stop just outside the boss's current slam radius. The previous
            // pad-relative target drove away from Rattle, and a fixed 9 m offset
            // exactly matched the checkpoint in the saved scene.
            var slamField = typeof(ScrapStormSentinel).GetField("slamRadius",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var slamRadius = slamField != null ? (float)slamField.GetValue(boss) : 3.4f;
            const float slamSafetyMargin = 1.25f;
            var routeSideBossOffset = slamRadius + slamSafetyMargin;
            var target = boss.transform.position - routeToBoss * routeSideBossOffset;
            if (!Physics.Raycast(target + Vector3.up * 12f, Vector3.down, out var targetGround, 24f,
                    motor.GroundSupportMask, QueryTriggerInteraction.Ignore))
            {
                boss.enabled = bossWasEnabled;
                Finish(false, $"Could not resolve walkable ground at Rattle camera approach point {target:F2}.");
                yield break;
            }
            target = targetGround.point;

            // Use the authored post-Boing landing checkpoint as the route start.
            // Resolve its ground at runtime rather than relying on marker pivot height.
            var startRay = new Vector3(landing.transform.position.x, landing.transform.position.y + 12f,
                landing.transform.position.z);
            if (!Physics.Raycast(startRay, Vector3.down, out var landingHit, 24f,
                    motor.GroundSupportMask, QueryTriggerInteraction.Ignore))
            {
                boss.enabled = bossWasEnabled;
                Finish(false, $"Could not resolve walkable ground under {landing.name} at {landing.transform.position:F2}.");
                yield break;
            }

            var controllerBottomOffset = controller.bounds.min.y - motor.transform.position.y;
            controller.enabled = false;
            motor.transform.SetPositionAndRotation(
                landingHit.point - Vector3.up * controllerBottomOffset + Vector3.up * controller.skinWidth,
                motor.transform.rotation);
            controller.enabled = true;
            motor.HardResetState();
            Physics.SyncTransforms();
            for (var i = 0; i < 8; i++) yield return null;

            _keyboard = InputSystem.AddDevice<Keyboard>();
            if (_keyboard == null)
            {
                boss.enabled = bossWasEnabled;
                input.DebugClear();
                Finish(false, "Could not add a temporary keyboard for the production Player InputAction map.");
                yield break;
            }

            Debug.Log($"[RattleCameraProbe] Starting production-action route trace from GulchFar landing "
                + $"{motor.transform.position:F2} toward Rattle's route-side camera approach {target:F2}. Synthetic keyboard drives "
                + "the real InputAction map; this is automated telemetry, not human comfort acceptance.");

            var elapsed = 0f;
            var settle = 0f;
            var firstOutOfFrame = string.Empty;
            var firstCompressedArm = string.Empty;
            var minimumArmRatio = float.PositiveInfinity;
            var visibleSamples = 0;
            var totalSamples = 0;
            var blockedSamples = 0;
            var peakFadeCount = 0;
            var peakFrame = 0;
            var reached = false;

            while (elapsed < TimeoutSeconds && motor.transform.position.y > -2f)
            {
                var distance = Vector3.Distance(motor.transform.position, target);
                var arrived = motor.IsGrounded && distance <= ArrivalRadius;
                var keys = arrived ? new KeyboardState() : KeyboardToward(target, motor.transform.position, camera.transform);
                InputSystem.QueueStateEvent(_keyboard, keys);

                yield return null;
                elapsed += Time.deltaTime;

                var bodyPoint = motor.transform.position + Vector3.up * 0.65f;
                var viewport = camera.WorldToViewportPoint(bodyPoint);
                var inFrame = viewport.z > 0f && viewport.x >= 0f && viewport.x <= 1f
                    && viewport.y >= 0f && viewport.y <= 1f;
                totalSamples++;
                if (inFrame) visibleSamples++;
                else if (firstOutOfFrame.Length == 0)
                    firstOutOfFrame = $"t={elapsed:F2}s pos={motor.transform.position:F2} viewport={viewport:F2}";

                var desiredArm = Mathf.Max(0.01f, collision.LastFinalDesiredDistanceForDiagnostics);
                var resolvedArm = rig.CameraArmDistanceForDiagnostics;
                var ratio = resolvedArm / desiredArm;
                minimumArmRatio = Mathf.Min(minimumArmRatio, ratio);
                var blocker = collision.LastFinalBlockingColliderNameForDiagnostics;
                if (ratio < MinimumReadableArmFraction && string.IsNullOrEmpty(firstCompressedArm))
                    firstCompressedArm = $"t={elapsed:F2}s ratio={ratio:F2} arm={resolvedArm:F2}/{desiredArm:F2}m blocker='{blocker}'";
                if (!string.IsNullOrEmpty(blocker)) blockedSamples++;

                var fadeCount = collision.HiddenOccluderCountForDiagnostics;
                if (fadeCount > peakFadeCount)
                {
                    peakFadeCount = fadeCount;
                    peakFrame = Time.frameCount;
                }
                if (_samples.Count < 80 && (Time.frameCount % 12 == 0 || !inFrame || ratio < MinimumReadableArmFraction))
                {
                    _samples.Add($"f={Time.frameCount} t={elapsed:F2}s p={motor.transform.position:F2} "
                        + $"vp={viewport:F2} visible={inFrame} arm={resolvedArm:F2}/{desiredArm:F2}m "
                        + $"blocker={(string.IsNullOrEmpty(blocker) ? "none" : blocker)} fades={fadeCount}");
                }

                if (arrived && motor.PlanarVelocity.magnitude <= 0.25f)
                {
                    settle += Time.deltaTime;
                    if (settle >= 0.35f)
                    {
                        reached = true;
                        break;
                    }
                }
                else settle = 0f;
            }

            // Once the route-side approach is reached, make one controlled 360-degree
            // orbit at the stop point. This gives the camera a reproducible player-look
            // stress case and records the exact collider when its arm is compressed.
            // It is diagnostic only; no camera tuning or scene state is changed.
            if (reached)
            {
                input.DebugSetMove(Vector2.zero);
                var rattleRenderers = boss.transform.Find("ART_MeshyBossVisual") != null
                    ? boss.transform.Find("ART_MeshyBossVisual").GetComponentsInChildren<Renderer>(true)
                    : boss.GetComponentsInChildren<Renderer>(true);
                var orbitElapsed = 0f;
                var orbitDuration = 360f / 135f; // CameraSettings_RainbowKingdom OrbitSensitivity.
                var nextOrbitSample = 0.25f;
                var orbitSamples = 0;
                while (orbitElapsed < orbitDuration)
                {
                    input.DebugSetLook(Vector2.right);
                    yield return null;
                    orbitElapsed += Time.deltaTime;
                    if (orbitElapsed < nextOrbitSample && orbitElapsed < orbitDuration) continue;
                    nextOrbitSample += 0.25f;
                    orbitSamples++;

                    var splatPoint = motor.transform.position + Vector3.up * 0.65f;
                    var splatViewport = camera.WorldToViewportPoint(splatPoint);
                    var splatVisible = splatViewport.z > 0f && splatViewport.x >= 0f
                        && splatViewport.x <= 1f && splatViewport.y >= 0f && splatViewport.y <= 1f;
                    var hasRattleBounds = false;
                    var rattleBounds = new Bounds();
                    for (var rendererIndex = 0; rendererIndex < rattleRenderers.Length; rendererIndex++)
                    {
                        var renderer = rattleRenderers[rendererIndex];
                        if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                        if (!hasRattleBounds)
                        {
                            rattleBounds = renderer.bounds;
                            hasRattleBounds = true;
                        }
                        else rattleBounds.Encapsulate(renderer.bounds);
                    }
                    var rattleViewport = camera.WorldToViewportPoint(hasRattleBounds ? rattleBounds.center : boss.transform.position);
                    var rattleVisible = rattleViewport.z > 0f && rattleViewport.x >= 0f
                        && rattleViewport.x <= 1f && rattleViewport.y >= 0f && rattleViewport.y <= 1f;
                    var desired = Mathf.Max(0.01f, collision.LastFinalDesiredDistanceForDiagnostics);
                    var resolved = rig.CameraArmDistanceForDiagnostics;
                    var blocker = collision.LastFinalBlockingColliderForDiagnostics;
                    var blockerName = blocker != null ? blocker.name : "none";
                    var blockerPath = blocker != null ? GetHierarchyPath(blocker.transform) : "none";
                    var blockerInfo = blocker != null
                        ? $"{blockerName} path='{blockerPath}' point={collision.LastFinalBlockingPointForDiagnostics:F2} "
                            + $"distance={collision.LastFinalBlockingDistanceForDiagnostics:F2}m"
                        : "none";
                    var fadeProxy = collision.LastFadeProxyColliderForDiagnostics;
                    var fadeProxyPath = fadeProxy != null ? GetHierarchyPath(fadeProxy.transform) : "none";
                    Debug.Log($"[RattleCameraOrbitProbe] sample={orbitSamples} yawProgress={orbitElapsed * 135f:F0}deg "
                        + $"splatVisible={splatVisible} splatVP={splatViewport:F2} rattleVisible={rattleVisible} "
                        + $"rattleVP={rattleViewport:F2} arm={resolved:F2}/{desired:F2}m "
                        + $"blocker={blockerInfo} fadeProxy='{fadeProxyPath}' fades={collision.HiddenOccluderCountForDiagnostics}");
                }
                input.DebugSetLook(Vector2.zero);
                for (var i = 0; i < 4; i++) yield return null;
            }

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            input.DebugClear();
            boss.enabled = bossWasEnabled;

            var report = $"from={landing.name}@{landingHit.point:F2}, target={target:F2}, final={motor.transform.position:F2}, "
                + $"grounded={motor.IsGrounded}, elapsed={elapsed:F2}s, routeReached={reached}, "
                + $"visible={visibleSamples}/{totalSamples} frames, firstOffscreen='{(firstOutOfFrame.Length == 0 ? "none" : firstOutOfFrame)}', "
                + $"minArmRatio={minimumArmRatio:F2}, firstCompressed='{(firstCompressedArm.Length == 0 ? "none" : firstCompressedArm)}', "
                + $"blockedFrames={blockedSamples}, peakFadeCount={peakFadeCount}@frame{peakFrame}. "
                + "Player camera comfort still requires a human orbit/traversal review.";
            var passed = reached && firstOutOfFrame.Length == 0;
            Debug.Log($"[RattleCameraProbe] {(passed ? "PASS" : "FAIL")}: {report}");
            for (var i = 0; i < _samples.Count; i++) Debug.Log($"[RattleCameraProbe] Sample {i + 1}: {_samples[i]}");
            Finish(passed, report);
        }

        private static KeyboardState KeyboardToward(Vector3 target, Vector3 position, Transform cameraTransform)
        {
            var desired = target - position;
            desired.y = 0f;
            var forward = cameraTransform.forward;
            var right = cameraTransform.right;
            forward.y = 0f;
            right.y = 0f;
            forward.Normalize();
            right.Normalize();
            var move = desired.sqrMagnitude > 0.001f
                ? new Vector2(Vector3.Dot(desired.normalized, right), Vector3.Dot(desired.normalized, forward))
                : Vector2.zero;
            var keys = new List<Key>(2);
            if (move.y >= 0.35f) keys.Add(Key.W);
            else if (move.y <= -0.35f) keys.Add(Key.S);
            if (move.x >= 0.35f) keys.Add(Key.D);
            else if (move.x <= -0.35f) keys.Add(Key.A);
            return new KeyboardState(keys.ToArray());
        }

        private static string GetHierarchyPath(Transform transform)
        {
            if (transform == null) return string.Empty;
            var path = transform.name;
            while (transform.parent != null)
            {
                transform = transform.parent;
                path = transform.name + "/" + path;
            }
            return path;
        }

        private void Finish(bool passed, string report)
        {
            if (_finished) return;
            _finished = true;
            if (_keyboard != null && _keyboard.added) InputSystem.RemoveDevice(_keyboard);
            Debug.Log($"[RattleCameraProbe] Finished: {(passed ? "PASS" : "FAIL")}. {report}");
            ArrivalPlayModeSmokeBridge.NotifyFinished(passed, report);
        }

    }
}
#endif
