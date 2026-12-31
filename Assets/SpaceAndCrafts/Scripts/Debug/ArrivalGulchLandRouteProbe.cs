#if UNITY_EDITOR
using System.Collections;
using System.Reflection;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.DebugTools;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    /// <summary>
    /// Focused Play Mode characterization for the required land route through Rainbow Creek.
    /// Attach only during a test: it steers the real Splat CharacterController and records
    /// route support, creek grounding, checkpoint activation, and any rescue-sized warp.
    /// </summary>
    public sealed class ArrivalGulchLandRouteProbe : MonoBehaviour
    {
        public const string ProbeBuildId = "Iter2539-LandRouteV4";
        private const string StartMarker = "ART_Checkpoint_Shelf";
        private const string EndMarker = "ART_Checkpoint_GulchFar";
        private const float LaneX = -1.2f;
        private const float RouteTimeout = 16f;
        private readonly RaycastHit[] _sightlineHits = new RaycastHit[64];

        private IEnumerator Start()
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                Debug.LogError("[GulchLandProbe] Refused: start through the isolated Arrival Play Mode menu.");
                Destroy(gameObject);
                yield break;
            }

            var motor = FindAnyObjectByType<SplatMotor>();
            var input = motor != null ? motor.GetComponent<SplatInputReader>() : null;
            var controller = motor != null ? motor.GetComponent<CharacterController>() : null;
            var respawn = motor != null ? motor.GetComponent<PlayerRespawn>() : null;
            var camera = Camera.main;
            var cameraRig = FindAnyObjectByType<PlatformingCameraRig>();
            var cameraCollision = FindAnyObjectByType<CameraCollision>();
            var questDirector = FindAnyObjectByType<WorldQuestDirector>();
            var startMarker = GameObject.Find(StartMarker);
            var endMarker = GameObject.Find(EndMarker);
            var farCheckpoint = endMarker != null ? endMarker.GetComponent<CheckpointVolume>() : null;
            var nearBankApproachField = typeof(CheckpointVolume).GetField("_gulchNearBankApproachSeen",
                BindingFlags.Instance | BindingFlags.NonPublic);
            var crossingActivatedField = typeof(CheckpointVolume).GetField("_gulchCrossingActivated",
                BindingFlags.Instance | BindingFlags.NonPublic);
            var creekDeck = GameObject.Find("World1_CreekCraftWalkway")?.GetComponent<Collider>();
            if (motor == null || input == null || controller == null || respawn == null
                || camera == null || cameraRig == null || cameraCollision == null
                || questDirector == null || startMarker == null || endMarker == null
                || farCheckpoint == null || nearBankApproachField == null || crossingActivatedField == null
                || creekDeck == null)
            {
                Finish(false, "[GulchLandProbe] FAIL: missing player, input, camera diagnostics, checkpoint, or quest system. "
                    + $"motor={motor != null}, input={input != null}, camera={camera != null}, "
                    + $"cameraRig={cameraRig != null}, cameraCollision={cameraCollision != null}, "
                    + $"checkpointOrQuest={questDirector != null && startMarker != null && endMarker != null}, "
                    + $"creekDeck={creekDeck != null}.", input);
                yield break;
            }

            input.DebugClear();
            // This probe is attached after Play Mode has started, so CheckpointVolume
            // may already have seen the ordinary spawn on the near bank. Clear only
            // its transient test latches before placing Splat directly on the far side.
            nearBankApproachField.SetValue(farCheckpoint, false);
            crossingActivatedField.SetValue(farCheckpoint, false);

            // Start on a known grounded position inside the far-bank landing area
            // before the first scene Update. This ensures CheckpointVolume cannot
            // observe a near-bank approach before the negative assertion begins.
            var farBank = endMarker.transform.position;
            farBank.x = LaneX;
            var controllerBottomOffset = controller.bounds.min.y - motor.transform.position.y;
            var farSupportRay = new Ray(farBank + Vector3.up * 8f, Vector3.down);
            if (!Physics.Raycast(farSupportRay, out var farSupportHit, 16f,
                    motor.GroundSupportMask, QueryTriggerInteraction.Ignore))
            {
                Finish(false, $"[GulchLandProbe] FAIL: could not place the negative assertion on far-bank walkable support near {farBank:F2}.", input);
                yield break;
            }

            farBank.y = farSupportHit.point.y - controllerBottomOffset + controller.skinWidth;
            controller.enabled = false;
            motor.transform.SetPositionAndRotation(farBank, Quaternion.identity);
            controller.enabled = true;
            motor.HardResetState();
            Physics.SyncTransforms();

            for (var settleFrame = 0; settleFrame < 6; settleFrame++)
            {
                yield return null;
                yield return new WaitForEndOfFrame();
            }

            var lookout = FindAnyObjectByType<CraftCreekLookout>();
            bool SupportedLookout(float z)
            {
                return lookout != null && Physics.Raycast(new Vector3(10f, 12f, z), Vector3.down,
                    out var hit, 28f, motor.GroundSupportMask, QueryTriggerInteraction.Ignore)
                    && hit.collider.transform.IsChildOf(lookout.transform) && hit.normal.y >= .7f;
            }
            if (!SupportedLookout(22.5f) || !SupportedLookout(25.2f))
            {
                Finish(false, "[GulchLandProbe] FAIL: creek lookout ramp or deck lacks walkable support.", input);
                yield break;
            }

            var negativePosition = motor.transform.position;
            var preearnedFarCheckpoint = questDirector.HasReachedCheckpoint("Checkpoint_GulchFar");
            if (preearnedFarCheckpoint)
            {
                Finish(false, "[GulchLandProbe] FAIL: negative checkpoint assertion requires a fresh isolated quest state; "
                    + "Checkpoint_GulchFar was already earned before the far-bank test completed.", input);
                yield break;
            }

            var negativeGrounded = motor.IsGrounded
                && (controller.collisionFlags & CollisionFlags.Below) != 0
                && motor.WalkableSupportUnderCapsuleForDiagnostics;
            var checkpointEarnedFromFarBankOnly = questDirector.HasReachedCheckpoint("Checkpoint_GulchFar");
            if (!negativeGrounded || checkpointEarnedFromFarBankOnly)
            {
                Finish(false, "[GulchLandProbe] FAIL: far-bank bypass was not safely rejected; "
                    + $"groundedWalkable={negativeGrounded}, checkpoint={checkpointEarnedFromFarBankOnly}, "
                    + $"position={negativePosition:F2}, support={farSupportHit.collider.name}@{farSupportHit.point:F2}.", input);
                yield break;
            }

            Debug.Log($"[GulchLandProbe] PASS: grounded far-bank position without a near-bank approach did not earn Checkpoint_GulchFar; "
                + $"position={negativePosition:F2}, support={farSupportHit.collider.name}@{farSupportHit.point:F2}.");

            // Restore the authored near-bank start before exercising the real land route.
            var start = startMarker.transform.position + Vector3.up * 0.7f;
            start.x = LaneX;
            controller.enabled = false;
            motor.transform.SetPositionAndRotation(start, Quaternion.identity);
            controller.enabled = true;
            motor.HardResetState();
            Physics.SyncTransforms();
            yield return new WaitForSeconds(0.3f);

            var target = endMarker.transform.position;
            target.x = LaneX;
            var previousPosition = motor.transform.position;
            var startedAt = Time.unscaledTime;
            var maxFrameStep = 0f;
            var maxHeightAboveSupport = 0f;
            var creekSamples = 0;
            var creekGroundedSamples = 0;
            var deckRaySamples = 0;
            var deckAlignedSamples = 0;
            var creekUnsupportedSamples = 0;
            var creekSupportRaySamples = 0;
            var firstCreekSupportIssue = "none";
            var rescueSizedWarp = false;
            var launchedAboveLandRoute = false;
            var reached = false;
            var frameIndex = 0;
            var cameraSampleCount = 0;
            var cameraCenterOffFrameCount = 0;
            var cameraBodyAnyInFrameCount = 0;
            var minimumActualArm = float.PositiveInfinity;
            var minimumFinalResolvedArm = float.PositiveInfinity;
            var maximumCameraCompression = 0f;
            var maximumDistinctBlockerCount = 0;
            var maximumBlockerSummary = "none";
            var maximumSightlineBlockerCount = 0;
            var maximumSightlineSummary = "none";
            var maximumHiddenOccluderCount = 0;
            var firstBadFrame = -1;
            var firstBadFrameSummary = "none";
            var firstBadFrameReason = "none";
            var maximumCompressionSummary = "none";
            while (Time.unscaledTime - startedAt < RouteTimeout)
            {
                var position = motor.transform.position;
                var direction = target - position;
                direction.y = 0f;
                if (direction.magnitude <= 0.7f)
                {
                    reached = true;
                    break;
                }

                var cameraTransform = Camera.main != null ? Camera.main.transform : motor.transform;
                var cameraForward = cameraTransform.forward;
                cameraForward.y = 0f;
                cameraForward.Normalize();
                var cameraRight = Vector3.Cross(Vector3.up, cameraForward).normalized;
                direction.Normalize();
                var move = new Vector2(Vector3.Dot(direction, cameraRight),
                    Vector3.Dot(direction, cameraForward));
                input.DebugSetMove(Vector2.ClampMagnitude(move, 1f));

                // SplatMotor calls CharacterController.Move from Update rather than
                // FixedUpdate. Resume after one motor update and then sample at the end
                // of that rendered frame so the camera diagnostics include LateUpdate.
                yield return null;
                yield return new WaitForEndOfFrame();
                position = motor.transform.position;

                var step = Vector3.Distance(position, previousPosition);
                maxFrameStep = Mathf.Max(maxFrameStep, step);
                rescueSizedWarp |= step > 1.5f;
                previousPosition = position;
                var supportClearance = position.y - motor.GroundSupportPoint.y;
                if (motor.IsGrounded)
                {
                    maxHeightAboveSupport = Mathf.Max(maxHeightAboveSupport, supportClearance);
                }
                else if (supportClearance > 1.35f) launchedAboveLandRoute = true;

                var bounds = controller.bounds;
                var torsoViewport = camera.WorldToViewportPoint(bounds.center);
                var feetViewport = camera.WorldToViewportPoint(new Vector3(bounds.center.x,
                    bounds.min.y + Mathf.Min(0.05f, bounds.extents.y * 0.1f), bounds.center.z));
                var headViewport = camera.WorldToViewportPoint(new Vector3(bounds.center.x,
                    bounds.max.y - Mathf.Min(0.05f, bounds.extents.y * 0.1f), bounds.center.z));
                var torsoInFrame = IsInsideViewport(torsoViewport);
                var feetInFrame = IsInsideViewport(feetViewport);
                var headInFrame = IsInsideViewport(headViewport);
                var bodyAnyInFrame = torsoInFrame || feetInFrame || headInFrame;
                var actualArm = cameraRig.CameraArmDistanceForDiagnostics;
                var desiredFinalArm = cameraCollision.LastFinalDesiredDistanceForDiagnostics;
                var resolvedFinalArm = cameraCollision.LastFinalResolvedDistanceForDiagnostics;
                var compression = Mathf.Max(0f, desiredFinalArm - resolvedFinalArm);
                var resolveBlocker = cameraCollision.LastResolveBlockingColliderNameForDiagnostics;
                var finalBlocker = cameraCollision.LastFinalBlockingColliderNameForDiagnostics;
                var alternateBlocker = cameraCollision.LastAlternateOrbitBlockerNameForDiagnostics;
                var blockerCount = CountDistinctBlockers(resolveBlocker, finalBlocker, alternateBlocker);
                var hasSupportRay = Physics.Raycast(bounds.center + Vector3.up * 0.1f,
                    Vector3.down, out var supportHit, bounds.extents.y + 0.75f,
                    motor.GroundSupportMask, QueryTriggerInteraction.Ignore);
                var supportSample = hasSupportRay && supportHit.collider != null
                    ? $"{supportHit.collider.name}@{supportHit.point:F2}"
                    : "none";
                var sightlineBlockerCount = FindNonFadedSightlineBlockers(camera.transform.position,
                    bounds.center, motor, out var sightlineSummary);
                var hiddenOccluderCount = cameraCollision.HiddenOccluderCountForDiagnostics;
                maximumHiddenOccluderCount = Mathf.Max(maximumHiddenOccluderCount, hiddenOccluderCount);
                var alternateOrbitUsed = cameraCollision.LastAlternateOrbitUsedForDiagnostics;
                var cameraBadReason = !bodyAnyInFrame ? "body-off-frame"
                    : sightlineBlockerCount > 0 ? "opaque-sightline-blocker"
                    : compression > 0.05f && !alternateOrbitUsed ? "camera-arm-compressed"
                    : string.Empty;
                var cameraBad = !string.IsNullOrEmpty(cameraBadReason);
                cameraSampleCount++;
                if (!torsoInFrame) cameraCenterOffFrameCount++;
                if (bodyAnyInFrame) cameraBodyAnyInFrameCount++;
                minimumActualArm = Mathf.Min(minimumActualArm, actualArm);
                minimumFinalResolvedArm = Mathf.Min(minimumFinalResolvedArm, resolvedFinalArm);
                if (compression > maximumCameraCompression)
                {
                    maximumCameraCompression = compression;
                    maximumCompressionSummary = FormatCameraSample(frameIndex, position,
                        torsoViewport, torsoInFrame, bodyAnyInFrame, actualArm, desiredFinalArm,
                        resolvedFinalArm, compression, blockerCount, supportSample,
                        sightlineSummary, sightlineBlockerCount, hiddenOccluderCount,
                        cameraRig, cameraCollision);
                }
                if (blockerCount > maximumDistinctBlockerCount)
                {
                    maximumDistinctBlockerCount = blockerCount;
                    maximumBlockerSummary = FormatCameraSample(frameIndex, position,
                        torsoViewport, torsoInFrame, bodyAnyInFrame, actualArm, desiredFinalArm,
                        resolvedFinalArm, compression, blockerCount, supportSample,
                        sightlineSummary, sightlineBlockerCount, hiddenOccluderCount,
                        cameraRig, cameraCollision);
                }
                if (sightlineBlockerCount > maximumSightlineBlockerCount)
                {
                    maximumSightlineBlockerCount = sightlineBlockerCount;
                    maximumSightlineSummary = FormatCameraSample(frameIndex, position,
                        torsoViewport, torsoInFrame, bodyAnyInFrame, actualArm, desiredFinalArm,
                        resolvedFinalArm, compression, blockerCount, supportSample,
                        sightlineSummary, sightlineBlockerCount, hiddenOccluderCount,
                        cameraRig, cameraCollision);
                }
                if (cameraBad && firstBadFrame < 0)
                {
                    firstBadFrame = frameIndex;
                    firstBadFrameReason = cameraBadReason;
                    firstBadFrameSummary = FormatCameraSample(frameIndex, position, torsoViewport,
                        torsoInFrame, bodyAnyInFrame, actualArm, desiredFinalArm,
                        resolvedFinalArm, compression, blockerCount, supportSample,
                        sightlineSummary, sightlineBlockerCount, hiddenOccluderCount,
                        cameraRig, cameraCollision);
                }

                if (position.z >= 29.5f && position.z <= 36.8f)
                {
                    creekSamples++;
                    var groundedOnWalkableSupport = motor.IsGrounded
                        && (controller.collisionFlags & CollisionFlags.Below) != 0
                        && motor.WalkableSupportUnderCapsuleForDiagnostics;
                    if (groundedOnWalkableSupport) creekGroundedSamples++;
                    else creekUnsupportedSamples++;

                    // Require support from the authored creek walkway itself, rather
                    // than any walkable surface elsewhere under the player.
                    var supportRay = new Ray(position + Vector3.up * 3f, Vector3.down);
                    var deckRayHit = creekDeck.Raycast(supportRay, out var deckHit, 8f);
                    var deckAligned = deckRayHit
                        && Mathf.Abs(motor.GroundSupportPoint.y - deckHit.point.y) <= 0.25f;
                    if (deckRayHit)
                    {
                        deckRaySamples++;
                        creekSupportRaySamples++;
                        if (groundedOnWalkableSupport && deckAligned)
                            deckAlignedSamples++;
                    }

                    if (firstCreekSupportIssue == "none"
                        && (!groundedOnWalkableSupport || !deckAligned))
                    {
                        firstCreekSupportIssue = $"frame={frameIndex}, player={position:F2}, "
                            + $"grounded={motor.IsGrounded}, walkable={motor.WalkableSupportUnderCapsuleForDiagnostics}, "
                            + $"below={(controller.collisionFlags & CollisionFlags.Below) != 0}, "
                            + $"supportRay={supportSample}, groundSupport={motor.GroundSupportPoint:F2}, "
                            + $"deck={(deckRayHit ? creekDeck.name + "@" + deckHit.point.ToString("F2") : "none")}, "
                            + $"deckAligned={deckAligned}";
                    }
                }

                frameIndex++;

                if (position.y < start.y - 4f)
                {
                    Finish(false, $"[GulchLandProbe] FAIL: fell below route before reaching checkpoint at {position:F2}.", input);
                    yield break;
                }

                yield return null;
            }

            input.DebugClear();
            yield return new WaitForSeconds(0.35f);
            var endPosition = motor.transform.position;
            var checkpointReached = questDirector.HasReachedCheckpoint("Checkpoint_GulchFar");
            var creekGrounding = creekSamples > 0 ? (float)creekGroundedSamples / creekSamples : 0f;
            var creekDeckSupport = creekSamples > 0 ? (float)deckAlignedSamples / creekSamples : 0f;
            var minimumActualArmSummary = cameraSampleCount > 0 ? minimumActualArm.ToString("F2") : "n/a";
            var minimumResolvedArmSummary = cameraSampleCount > 0 ? minimumFinalResolvedArm.ToString("F2") : "n/a";
            var pass = reached && checkpointReached && !rescueSizedWarp && !launchedAboveLandRoute
                && creekSamples >= 5 && creekGrounding >= 0.9f && creekDeckSupport >= 0.9f
                && maxHeightAboveSupport <= 0.4f;
            var line = $"[GulchLandProbe] {(pass ? "PASS" : "FAIL")}: start=({LaneX:F2},{start.z:F2}), "
                + $"end={endPosition:F2}, reached={reached}, checkpoint={checkpointReached}, "
                + $"creekGrounded={creekGroundedSamples}/{creekSamples}, unsupported={creekUnsupportedSamples}, "
                + $"deckRay={deckRaySamples}/{creekSamples}, deckAligned={deckAlignedSamples}/{creekSamples}, "
                + $"creekSupportRaySamples={creekSupportRaySamples}, "
                + $"creekSupport={creekGrounding:P0}, creekDeckSupport={creekDeckSupport:P0}, "
                + $"firstCreekSupportIssue=[{firstCreekSupportIssue}], "
                + $"maxHeightAboveSupport={maxHeightAboveSupport:F2}m, rescueWarp={rescueSizedWarp}, "
                + $"unexpectedLaunch={launchedAboveLandRoute}, maxFrameStep={maxFrameStep:F2}m. "
                + $"Camera: samples={cameraSampleCount}, centerOffFrame={cameraCenterOffFrameCount}, "
                + $"bodyAnyInFrame={cameraBodyAnyInFrameCount}/{cameraSampleCount}, "
                + $"minActualArm={minimumActualArmSummary}m, minFinalResolvedArm={minimumResolvedArmSummary}m, "
                + $"maxCompression={maximumCameraCompression:F2}m at [{maximumCompressionSummary}], "
                + $"maxDistinctBlockers={maximumDistinctBlockerCount} at [{maximumBlockerSummary}], "
                + $"maxNonFadedSightlineBlockers={maximumSightlineBlockerCount} at [{maximumSightlineSummary}], "
                + $"maxHiddenOccluders={maximumHiddenOccluderCount} (diagnostic only), "
                + $"firstBadFrame={ (firstBadFrame >= 0 ? firstBadFrame.ToString() + " reason=" + firstBadFrameReason + " [" + firstBadFrameSummary + "]" : "none")}.";
            if (firstBadFrame >= 0)
                Debug.LogWarning($"[GulchLandProbe][FirstBadFrame] frame={firstBadFrame}, reason={firstBadFrameReason}: {firstBadFrameSummary}");
            if (maximumCameraCompression > 0.05f)
                Debug.Log($"[GulchLandProbe][MaxCompression] {maximumCompressionSummary}");
            Finish(pass, line, input);
        }

        private void Finish(bool pass, string report, SplatInputReader input = null)
        {
            input?.DebugClear();
            if (pass) Debug.Log(report);
            else Debug.LogError(report);
            ArrivalPlayModeSmokeBridge.NotifyFinished(pass, report);
            Destroy(gameObject);
        }

        private static bool IsInsideViewport(Vector3 point)
        {
            return point.z > 0f && point.x >= 0f && point.x <= 1f
                && point.y >= 0f && point.y <= 1f;
        }

        private static int CountDistinctBlockers(string resolve, string final, string alternate)
        {
            var first = string.IsNullOrEmpty(resolve) ? null : resolve;
            var second = string.IsNullOrEmpty(final) ? null : final;
            var third = string.IsNullOrEmpty(alternate) ? null : alternate;
            var count = first != null ? 1 : 0;
            if (second != null && second != first) count++;
            if (third != null && third != first && third != second) count++;
            return count;
        }

        private int FindNonFadedSightlineBlockers(Vector3 origin, Vector3 torso,
            SplatMotor motor, out string summary)
        {
            summary = "none";
            var offset = torso - origin;
            var distance = offset.magnitude;
            if (distance <= 0.01f)
                return 0;

            var hitCount = Physics.RaycastNonAlloc(origin, offset / distance, _sightlineHits,
                distance, ~0, QueryTriggerInteraction.Ignore);
            var nearestDistance = float.PositiveInfinity;
            var nearestHit = default(RaycastHit);
            var blockerCount = 0;
            for (var i = 0; i < hitCount; i++)
            {
                var hit = _sightlineHits[i];
                var collider = hit.collider;
                if (collider == null || collider.gameObject.layer == 31
                    || collider.GetComponentInParent<SplatMotor>() == motor
                    || CameraCastIgnore.IsIgnored(collider)
                    || collider.GetComponentInParent<CameraOcclusionFadeTarget>() != null)
                {
                    continue;
                }

                blockerCount++;
                if (hit.distance < nearestDistance)
                {
                    nearestDistance = hit.distance;
                    nearestHit = hit;
                }
            }

            if (blockerCount > 0)
            {
                summary = $"{nearestHit.collider.name}, distance={nearestHit.distance:F2}m, "
                    + $"point={nearestHit.point:F2}, validHits={blockerCount}"
                    + (hitCount == _sightlineHits.Length ? ", hitBufferSaturated=true" : string.Empty);
            }

            return blockerCount;
        }

        private static string FormatCameraSample(int frameIndex, Vector3 position,
            Vector3 torsoViewport, bool torsoInFrame, bool bodyAnyInFrame, float actualArm,
            float desiredFinalArm, float resolvedFinalArm, float compression, int blockerCount,
            string supportSample, string sightlineSummary, int sightlineBlockerCount,
            int hiddenOccluderCount, PlatformingCameraRig cameraRig, CameraCollision cameraCollision)
        {
            return $"frame={frameIndex}, player={position:F2}, viewport={torsoViewport:F3}, "
                + $"torsoInFrame={torsoInFrame}, bodyAnyInFrame={bodyAnyInFrame}, "
                + $"actualArm={actualArm:F2}m, resolveArm="
                + $"{cameraCollision.LastResolveDesiredDistanceForDiagnostics:F2}->"
                + $"{cameraCollision.LastResolveResolvedDistanceForDiagnostics:F2}m, "
                + $"resolveBlocker={Blocker(cameraCollision.LastResolveBlockingColliderNameForDiagnostics, cameraCollision.LastResolveBlockingPointForDiagnostics, cameraCollision.LastResolveBlockingDistanceForDiagnostics)}, "
                + $"finalArm={desiredFinalArm:F2}->{resolvedFinalArm:F2}m, compression={compression:F2}m, "
                + $"finalBlocker={Blocker(cameraCollision.LastFinalBlockingColliderNameForDiagnostics, cameraCollision.LastFinalBlockingPointForDiagnostics, cameraCollision.LastFinalBlockingDistanceForDiagnostics)}, "
                + $"alternate={cameraCollision.LastAlternateOrbitAttemptedForDiagnostics}/"
                + $"{cameraCollision.LastAlternateOrbitUsedForDiagnostics}, candidate="
                + $"{cameraCollision.LastAlternateOrbitCandidateIndexForDiagnostics}, "
                + $"reason={cameraCollision.LastAlternateOrbitRecoveryReasonForDiagnostics}, "
                + $"alternateBlocker={cameraCollision.LastAlternateOrbitBlockerNameForDiagnostics}, "
                + $"alternatePosition={cameraCollision.LastAlternateOrbitPositionForDiagnostics:F2}, "
                + $"orbitYaw={cameraRig.YawForDiagnostics:F1}, supportRay={supportSample}, "
                + $"nonFadedSightlineBlockers={sightlineBlockerCount} [{sightlineSummary}], "
                + $"hiddenOccluders={hiddenOccluderCount}(diagnostic-only), "
                + $"distinctBlockers={blockerCount}.";
        }

        private static string Blocker(string name, Vector3 point, float distance)
        {
            return string.IsNullOrEmpty(name) ? "none" : $"{name}@{point:F2} ({distance:F2}m)";
        }
    }
}
#endif
