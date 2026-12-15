#if UNITY_EDITOR
using System.Collections;
using System.IO;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using SpaceAndCrafts.VFX;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.DebugTools
{
    /// <summary>
    /// Proves Doom Orb fuse cancellation using the production camera-center
    /// WaterGun InputAction in an isolated fresh-save Arrival scene.
    /// </summary>
    public sealed class ArrivalDoomOrbWaterProbe : MonoBehaviour
    {
        // At this close but normal combat distance, the Doom Orb body fills enough
        // of the view for a center-screen shot to be a reliable hit check.
        private const float StageDistance = 2.5f;
        private const float FuseProgressBeforeShot = 0.25f;
        private const float FuseTimeoutSeconds = 8f;
        private const float InputTimeoutSeconds = 1.5f;

        private Mouse _reviewMouse;

        private IEnumerator Start()
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive
                || !PersistentStoragePaths.IsWithinRoot(PlayerProgressSave.SavePath)
                || SceneManager.GetActiveScene().name != "RainbowWorld_Arrival")
            {
                Finish(false, "Refused: expected an isolated-save RainbowWorld_Arrival session.");
                yield break;
            }

            var orb = FindAnyObjectByType<ScrapDoomOrb>();
            var motor = FindAnyObjectByType<SplatMotor>();
            var controller = motor != null ? motor.GetComponent<CharacterController>() : null;
            var input = motor != null ? motor.GetComponent<SplatInputReader>() : null;
            var ability = motor != null ? motor.GetComponent<SplatAbilityController>() : null;
            var cameraRig = FindAnyObjectByType<PlatformingCameraRig>();
            var camera = Camera.main;
            if (orb == null || motor == null || controller == null || input == null
                || ability == null || cameraRig == null || camera == null)
            {
                Finish(false, $"Required actor missing: orb={orb != null}, Splat={motor != null}, "
                    + $"controller={controller != null}, input={input != null}, ability={ability != null}, "
                    + $"cameraRig={cameraRig != null}, mainCamera={camera != null}.");
                yield break;
            }

            var playerActionMap = input.ActionAsset != null
                ? input.ActionAsset.FindActionMap("Player", throwIfNotFound: false)
                : null;
            var waterAction = playerActionMap != null
                ? playerActionMap.FindAction("WaterGun", throwIfNotFound: false)
                : null;
            if (waterAction == null || !waterAction.enabled)
            {
                Finish(false, $"Production WaterGun InputAction is missing/disabled: action={waterAction != null}, enabled={waterAction != null && waterAction.enabled}.");
                yield break;
            }

            _reviewMouse = InputSystem.AddDevice<Mouse>();
            if (_reviewMouse == null)
            {
                Finish(false, "Could not add a test Mouse for the production <Mouse>/leftButton WaterGun binding.");
                yield break;
            }

            DisableOtherReactiveCraft(orb);

            var orbCollider = orb.GetComponent<SphereCollider>();
            if (orbCollider == null || !orbCollider.enabled)
            {
                Finish(false, "Doom Orb's enabled trigger body collider is missing.");
                yield break;
            }

            var away = Vector3.ProjectOnPlane(motor.transform.position - orb.transform.position, Vector3.up);
            if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
            away.Normalize();
            var desiredPosition = orb.transform.position + away * StageDistance;
            if (!TryGetSupportedPosition(desiredPosition, motor.GroundSupportMask, out var stagingPosition))
            {
                // Try the open-route +Z approach if the original player-side point is not supported.
                desiredPosition = orb.transform.position + Vector3.forward * StageDistance;
                if (!TryGetSupportedPosition(desiredPosition, motor.GroundSupportMask, out stagingPosition))
                {
                    Finish(false, $"Could not find supported staging land {StageDistance:F2} m from Doom Orb.");
                    yield break;
                }
            }

            PlacePlayer(motor, controller, stagingPosition, orb.transform.position - stagingPosition);
            cameraRig.GuideLookAt(orbCollider.bounds.center, duration: 60f, pitchDegrees: 10f);
            Physics.SyncTransforms();

            var settle = 0f;
            while (settle < 1.5f && (!motor.IsGrounded || !motor.WalkableSupportUnderCapsuleForDiagnostics))
            {
                settle += Time.deltaTime;
                yield return null;
            }

            if (!motor.IsGrounded || !motor.WalkableSupportUnderCapsuleForDiagnostics)
            {
                Finish(false, $"Splat did not settle on supported land: grounded={motor.IsGrounded}, "
                    + $"walkable={motor.WalkableSupportUnderCapsuleForDiagnostics}, pos={motor.transform.position:F3}.");
                yield break;
            }

            var fuseWait = 0f;
            while (fuseWait < FuseTimeoutSeconds
                && (!orb.IsFusingForDiagnostics || orb.FuseProgressForDiagnostics < FuseProgressBeforeShot))
            {
                fuseWait += Time.deltaTime;
                yield return null;
            }

            if (!orb.IsFusingForDiagnostics || orb.FuseProgressForDiagnostics < FuseProgressBeforeShot)
            {
                Finish(false, $"Doom Orb did not reach a visible live fuse in {fuseWait:F2}s: "
                    + $"fusing={orb.IsFusingForDiagnostics}, progress={orb.FuseProgressForDiagnostics:F2}, "
                    + $"canTelegraph={orb.CanTelegraphForDiagnostics}, distance={Vector3.Distance(orbCollider.bounds.center, camera.transform.position):F2}m.");
                yield break;
            }

            // Recheck the live gameplay camera center ray after the fuse wait so
            // camera motion cannot stale the target selection before the production shot.
            var aimWait = 0f;
            var aimReady = false;
            var aimHitName = "none";
            var orbViewport = Vector3.zero;
            var aimHit = default(RaycastHit);
            var framingZone = FindAnyObjectByType<CameraFramingZone>();
            var framingZoneCollider = framingZone != null ? framingZone.GetComponent<Collider>() : null;
            var framingZoneIgnored = SplatAbilityController.IsCameraFramingTrigger(framingZoneCollider);
            if (!framingZoneIgnored)
            {
                Finish(false, $"Could not verify production framing-volume filter: zone={framingZone != null}, "
                    + $"collider={framingZoneCollider != null}, trigger={framingZoneCollider != null && framingZoneCollider.isTrigger}.");
                yield break;
            }
            while (aimWait < 3f && !aimReady)
            {
                yield return null;
                orbViewport = camera.WorldToViewportPoint(orbCollider.bounds.center);
                var aimRay = camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                var rayHits = Physics.RaycastAll(aimRay, 15f, ~0, QueryTriggerInteraction.Collide);
                var nearestAcceptedDistance = float.PositiveInfinity;
                aimHit = default;
                for (var i = 0; i < rayHits.Length; i++)
                {
                    var candidate = rayHits[i].collider;
                    if (candidate == null || candidate.transform == motor.transform
                        || candidate.transform.IsChildOf(motor.transform)
                        || rayHits[i].distance >= nearestAcceptedDistance)
                        continue;

                    if (SplatAbilityController.IsCameraFramingTrigger(candidate))
                    {
                        framingZoneIgnored = true;
                        continue;
                    }

                    var isReactiveCraft = candidate.GetComponentInParent<IWaterReactiveCraft>() != null;
                    var isBoss = candidate.GetComponentInParent<ScrapStormSentinel>() != null;
                    if (candidate.isTrigger && !isReactiveCraft && !isBoss) continue;
                    aimHit = rayHits[i];
                    nearestAcceptedDistance = rayHits[i].distance;
                }

                aimHitName = aimHit.collider != null ? aimHit.collider.name : "none";
                aimReady = aimHit.collider != null
                    && aimHit.collider.GetComponentInParent<ScrapDoomOrb>() == orb
                    && framingZoneIgnored
                    && orbViewport.z > 0f
                    && Mathf.Abs(orbViewport.x - 0.5f) < 0.12f
                    && Mathf.Abs(orbViewport.y - 0.5f) < 0.12f;
                if (!aimReady && _reviewMouse != null && orbViewport.z > 0f)
                {
                    // Compensate the authored camera's shoulder offset with a guide
                    // point derived from actual viewport error. This only turns the
                    // live camera; the acceptance ray remains the gameplay center ray.
                    var hFov = 2f * Mathf.Atan(Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * 0.5f)
                        * camera.aspect) * Mathf.Rad2Deg;
                    var yawError = Mathf.Atan((orbViewport.x - 0.5f) * 2f
                        * Mathf.Tan(hFov * Mathf.Deg2Rad * 0.5f)) * Mathf.Rad2Deg;
                    var pitchError = Mathf.Atan((0.5f - orbViewport.y) * 2f
                        * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * 0.5f)) * Mathf.Rad2Deg;
                    var toOrb = Vector3.ProjectOnPlane(orbCollider.bounds.center - cameraRig.transform.position,
                        Vector3.up);
                    var cameraRight = Vector3.ProjectOnPlane(camera.transform.right, Vector3.up).normalized;
                    var correctedGuidePoint = orbCollider.bounds.center
                        + cameraRight * (toOrb.magnitude * Mathf.Tan(yawError * Mathf.Deg2Rad));
                    cameraRig.GuideLookAt(correctedGuidePoint, duration: 60f,
                        pitchDegrees: Mathf.Clamp(10f + pitchError, 5f, 24f));
                }
                aimWait += Time.unscaledDeltaTime;
            }

            Debug.Log($"[ArrivalDoomOrbWaterProbe] Pre-shot camera-center target selection: "
                + $"ignoredCameraFramingZone={framingZoneIgnored}, selected={aimHitName}, "
                + $"selectedIsDoomOrb={(aimHit.collider != null && aimHit.collider.GetComponentInParent<ScrapDoomOrb>() == orb)}, "
                + $"orbViewport=({orbViewport.x:F3},{orbViewport.y:F3},{orbViewport.z:F2}), "
                + $"fuseProgress={orb.FuseProgressForDiagnostics:F2}, aimWait={aimWait:F2}s.");

            if (!aimReady)
            {
                Finish(false, $"Gameplay camera did not settle on the Orb immediately before firing within {aimWait:F2}s: "
                    + $"firstHit={aimHitName}, "
                    + $"orbViewport=({orbViewport.x:F3},{orbViewport.y:F3},{orbViewport.z:F2}), "
                    + $"fuseProgress={orb.FuseProgressForDiagnostics:F2}, "
                    + $"player={motor.transform.position:F3}, camera={camera.transform.position:F3}.");
                yield break;
            }

            var tell = FindNamedRenderer(orb.transform, "ART_DoomOrbBlastTell");
            var liveProgress = orb.FuseProgressForDiagnostics;
            var liveViewport = camera.WorldToViewportPoint(orbCollider.bounds.center);
            var liveDistance = Vector3.Distance(motor.transform.position, orb.transform.position);
            if (tell == null || !tell.enabled)
            {
                Finish(false, $"Fuse became active but the authored ground tell renderer is absent/off: tell={tell != null}, enabled={tell != null && tell.enabled}.");
                yield break;
            }

            var fuseCapture = CapturePath("doom-orb-live-fuse-iter2682.png");
            ScreenCapture.CaptureScreenshot(fuseCapture);
            Debug.Log($"[ArrivalDoomOrbWaterProbe][FuseCapture] path={fuseCapture}, progress={liveProgress:F2}, "
                + $"distance={liveDistance:F2}m, viewport=({liveViewport.x:F3},{liveViewport.y:F3}), tellVisible={tell.enabled}.");
            yield return new WaitForEndOfFrame();

            var shotsBefore = ability.WaterShotsForDiagnostics;
            var hitsBefore = ability.WaterHitsForDiagnostics;
            var receivedBefore = orb.WaterShotsReceivedForDiagnostics;
            var cooledCueCountBefore = orb.FuseCooledToastCountForDiagnostics;

            // Queue the actual bound left-button control; SplatInputReader reads this
            // enabled InputAction and SplatAbilityController performs its normal raycast.
            InputSystem.QueueDeltaStateEvent(_reviewMouse.leftButton, (byte)1);
            yield return null;
            var controlPath = waterAction.activeControl != null
                ? waterAction.activeControl.path
                : "none";
            InputSystem.QueueDeltaStateEvent(_reviewMouse.leftButton, (byte)0);

            var inputWait = 0f;
            while (inputWait < InputTimeoutSeconds
                && ability.WaterShotsForDiagnostics <= shotsBefore)
            {
                inputWait += Time.unscaledDeltaTime;
                yield return null;
            }

            if (ability.WaterShotsForDiagnostics <= shotsBefore)
            {
                Finish(false, $"Real WaterGun InputAction did not produce a shot: action={waterAction.name}, "
                    + $"mouseControl={controlPath}, held={input.WaterGunHeld}, pressed={input.WaterGunPressedThisFrame}.");
                yield break;
            }

            Debug.Log($"[ArrivalDoomOrbWaterProbe][ProductionShot] action={waterAction.name}, control={controlPath}, "
                + $"shots={shotsBefore}->{ability.WaterShotsForDiagnostics}, rayHits={ability.LastWaterRaycastHitCountForDiagnostics}, "
                + $"bufferCapacitySaturated={ability.LastWaterRaycastBufferSaturatedForDiagnostics}, "
                + $"firstRawHit={ability.LastWaterFirstRawHitColliderNameForDiagnostics}, "
                + $"firstRawLayer={ability.LastWaterFirstRawHitLayerForDiagnostics}, "
                + $"firstRawTrigger={ability.LastWaterFirstRawHitIsTriggerForDiagnostics}, "
                + $"firstRawDistance={ability.LastWaterFirstRawHitDistanceForDiagnostics:F3}, "
                + $"firstRawPlayerOrChild={ability.LastWaterFirstRawHitIsPlayerSelfOrChildForDiagnostics}, "
                + $"firstRawCameraFraming={ability.LastWaterFirstRawHitIsCameraFramingTriggerForDiagnostics}, "
                + $"firstRawReactiveParent={ability.LastWaterFirstRawHitHasReactiveCraftParentForDiagnostics}, "
                + $"firstRawBossParent={ability.LastWaterFirstRawHitHasBossParentForDiagnostics}, "
                + $"rayOrigin={ability.LastWaterRayOriginForDiagnostics:F3}, rayDirection={ability.LastWaterRayDirectionForDiagnostics:F3}, "
                + $"selected={ability.LastWaterSelectedColliderNameForDiagnostics}, "
                + $"selectedTrigger={ability.LastWaterSelectedColliderIsTriggerForDiagnostics}, "
                + $"reactiveTargetResolved={ability.LastWaterReactiveTargetResolvedForDiagnostics}, "
                + $"reactiveTargetType={ability.LastWaterReactiveTargetTypeForDiagnostics}, "
                + $"receiveCalled={ability.LastWaterReceiveWaterShotCalledForDiagnostics}, "
                + $"receiveAccepted={ability.LastWaterReceiveWaterShotAcceptedForDiagnostics}, "
                + $"orbReceived={receivedBefore}->{orb.WaterShotsReceivedForDiagnostics}.");

            // Allow the enemy's LateUpdate animation and the water particles one frame
            // to reflect the successful production hit before checking visible feedback.
            yield return null;
            var tellCleared = tell != null && !tell.enabled;
            var staggered = orb.IsWaterStaggeredForDiagnostics;
            var hitDelta = ability.WaterHitsForDiagnostics - hitsBefore;
            var orbHitDelta = orb.WaterShotsReceivedForDiagnostics - receivedBefore;
            var flameCyan = IsOrbFlameCyan(orb);
            var sparksDelta = ReadOrbSparkCount() - _sparkCountBefore;
            const string cooledFuseCue = "Doom Orb fuse cooled!";
            var toastHud = GameplayToastHud.Instance;
            var cooledCueCountAfterFirstHit = orb.FuseCooledToastCountForDiagnostics;
            var toastAfterFirstHit = toastHud != null ? toastHud.CurrentMessage : string.Empty;
            var followupStaggerHitAccepted = orb.ReceiveWaterShot(
                orbCollider.bounds.center, camera.transform.forward, 0.85f);
            var cooledCueCountAfterFollowup = orb.FuseCooledToastCountForDiagnostics;
            var toastAfterFollowup = toastHud != null ? toastHud.CurrentMessage : string.Empty;
            var cooledCueCountDelta = cooledCueCountAfterFirstHit - cooledCueCountBefore;
            var cueExactlyOnce = cooledCueCountDelta == 1
                && cooledCueCountAfterFollowup == cooledCueCountAfterFirstHit
                && !followupStaggerHitAccepted;
            var cueMessageVisible = toastAfterFirstHit == cooledFuseCue
                && toastAfterFollowup == cooledFuseCue;
            if (!staggered || orb.IsFusingForDiagnostics || !tellCleared
                || hitDelta <= 0 || orbHitDelta <= 0 || !flameCyan || sparksDelta < 7
                || !cueExactlyOnce || !cueMessageVisible)
            {
                Finish(false, $"Cancel assertion failed: hits={hitDelta}, orbReceived={orbHitDelta}, "
                    + $"staggered={staggered}, stillFusing={orb.IsFusingForDiagnostics}, tellCleared={tellCleared}, "
                    + $"cyanFlame={flameCyan}, sparkDelta={sparksDelta}, shots={shotsBefore}->{ability.WaterShotsForDiagnostics}, "
                    + $"toast='{toastAfterFirstHit}', cueCountDelta={cooledCueCountDelta}, "
                    + $"followupAccepted={followupStaggerHitAccepted}, cueCountAfterFollowup={cooledCueCountAfterFollowup}.");
                yield break;
            }

            var cancelledViewport = camera.WorldToViewportPoint(orbCollider.bounds.center);
            yield return new WaitForEndOfFrame();
            var staggerCapture = CapturePath("doom-orb-water-cancel-iter2682.png");
            ScreenCapture.CaptureScreenshot(staggerCapture);
            Debug.Log($"[ArrivalDoomOrbWaterProbe][CancelCapture] path={staggerCapture}, "
                + $"input={controlPath}, waterShots={shotsBefore}->{ability.WaterShotsForDiagnostics}, "
                + $"waterHits={hitsBefore}->{ability.WaterHitsForDiagnostics}, orbReceived={receivedBefore}->{orb.WaterShotsReceivedForDiagnostics}, "
                + $"staggered={staggered}, fuseProgress={orb.FuseProgressForDiagnostics:F2}, tellCleared={tellCleared}, "
                + $"cyanFlame={flameCyan}, sparkDelta={sparksDelta}, toast='{toastAfterFollowup}', "
                + $"cooledCueCountDelta={cooledCueCountDelta}, followupAccepted={followupStaggerHitAccepted}, "
                + $"viewport=({cancelledViewport.x:F3},{cancelledViewport.y:F3}), "
                + $"distance={liveDistance:F2}m.");

            // Keep the hit frame alive until ScreenCapture has read the exact water
            // jet/spark frame before the isolated harness exits.
            yield return new WaitForEndOfFrame();
            Finish(true, $"Doom Orb isolated water cancellation PASSED at {liveDistance:F2}m. "
                + $"Production mouse InputAction fired {ability.WaterShotsForDiagnostics - shotsBefore} shot(s), "
                + $"registered {hitDelta} water hit(s), the Orb entered stagger, cleared the tell, "
                + $"turned cyan, emitted at least {sparksDelta} new pooled sparks, and displayed the fuse-cooled cue once. "
                + $"Captures: {Path.GetFileName(fuseCapture)}, {Path.GetFileName(staggerCapture)}.");
        }

        private int _sparkCountBefore;

        private void Awake()
        {
            CraftVfxPool.Ensure();
            _sparkCountBefore = ReadOrbSparkCount();
        }

        private void OnDestroy()
        {
            if (_reviewMouse != null && _reviewMouse.added) InputSystem.RemoveDevice(_reviewMouse);
        }

        private static void DisableOtherReactiveCraft(ScrapDoomOrb orb)
        {
            var behaviours = FindObjectsByType<MonoBehaviour>();
            foreach (var behaviour in behaviours)
            {
                if (behaviour != null && behaviour != orb && behaviour.isActiveAndEnabled
                    && behaviour is IWaterReactiveCraft)
                {
                    behaviour.enabled = false;
                }
            }
        }

        private static bool TryGetSupportedPosition(Vector3 sample, int supportMask, out Vector3 position)
        {
            if (Physics.Raycast(sample + Vector3.up * 8f, Vector3.down, out var hit, 16f,
                    supportMask, QueryTriggerInteraction.Ignore))
            {
                position = hit.point + Vector3.up * 0.05f;
                return true;
            }

            position = default;
            return false;
        }

        private static void PlacePlayer(SplatMotor motor, CharacterController controller,
            Vector3 position, Vector3 towardTarget)
        {
            controller.enabled = false;
            motor.transform.SetPositionAndRotation(position,
                Quaternion.LookRotation(Vector3.ProjectOnPlane(towardTarget, Vector3.up).normalized, Vector3.up));
            motor.HardResetState();
            controller.enabled = true;
            Physics.SyncTransforms();
        }

        private static Renderer FindNamedRenderer(Transform root, string targetName)
        {
            if (root == null) return null;
            var all = root.GetComponentsInChildren<Transform>(true);
            foreach (var part in all)
            {
                if (part == null || part.name != targetName) continue;
                return part.GetComponent<Renderer>() ?? part.GetComponentInChildren<Renderer>(true);
            }

            return null;
        }

        private static bool IsOrbFlameCyan(ScrapDoomOrb orb)
        {
            var flame = FindNamedRenderer(orb.transform, "Craft_DoomOrbFuseFlame");
            if (flame == null) return false;
            var block = new MaterialPropertyBlock();
            flame.GetPropertyBlock(block);
            var color = block.GetColor(Shader.PropertyToID("_BaseColor"));
            return color.g > color.r * 1.5f && color.b > color.r * 1.5f;
        }

        private static int ReadOrbSparkCount()
        {
            var particles = GameObject.Find("FX_Pool_Sparkles");
            var system = particles != null ? particles.GetComponent<ParticleSystem>() : null;
            return system != null ? system.particleCount : 0;
        }

        private static string CapturePath(string fileName)
        {
            var directory = Path.Combine(Application.dataPath, "..", "Logs", "score-comparison");
            Directory.CreateDirectory(directory);
            return Path.GetFullPath(Path.Combine(directory, fileName));
        }

        private void Finish(bool pass, string summary)
        {
            Debug.Log((pass ? "[ArrivalDoomOrbWaterProbe] PASSED\n" : "[ArrivalDoomOrbWaterProbe] FAILED\n") + summary);
            ArrivalPlayModeSmokeBridge.NotifyFinished(pass, summary);
            Destroy(gameObject);
        }
    }
}
#endif
