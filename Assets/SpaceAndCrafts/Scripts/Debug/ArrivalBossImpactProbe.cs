#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Text;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.DebugTools
{
    /// <summary>
    /// Isolated, test-only trace of a genuine phase-one Rattle SlamCycle impact.
    /// This stages Splat before combat, unlocks the boss through the public build
    /// event in a fresh isolated save, and observes the ordinary attack coroutine.
    /// It never invokes damage, knockback, or private boss methods.
    /// </summary>
    public sealed class ArrivalBossImpactProbe : MonoBehaviour
    {
        private const string TestInventionId = "boing_o_matic";
        private const float StagingRadius = 3.0f;
        private const float ImpactTraceDuration = 1f;
        private const float NeutralRecoveryDuration = 1f;
        private const float BackstepRecoveryDuration = 0.35f;
        private const float AttackWaitLimit = 12f;
        private const float PeripheralCameraSampleInterval = 0.12f;

        private static readonly Vector2[] PeripheralViewportSamples =
        {
            new Vector2(0.06f, 0.50f), // left edge
            new Vector2(0.94f, 0.50f), // right edge
            new Vector2(0.50f, 0.08f), // upper edge
            new Vector2(0.50f, 0.92f), // lower edge
            new Vector2(0.10f, 0.14f), // lower-left corner
            new Vector2(0.90f, 0.14f)  // lower-right corner
        };

        private sealed class PeripheralBlockerSummary
        {
            public string label;
            public string colliderName;
            public int samples;
            public float nearestDistance = float.PositiveInfinity;
            public Rect latestViewportBounds;
            public float largestViewportCoverage;
            public string rendererName;
            public bool hasExplicitFadeTarget;
            public bool isCameraFadeProxy;
            public int layer;
        }

        private readonly StringBuilder _report = new StringBuilder(2048);
        private readonly Dictionary<string, PeripheralBlockerSummary> _peripheralBlockers = new();
        private SplatInputReader _inputReader;
        private bool _neutralRecovery;
        private bool _backstepAfterNeutral;
        private int _peripheralCameraFrameSamples;

        public void ConfigureRecoveryObservation(bool neutralRecovery, bool backstepAfterNeutral)
        {
            _neutralRecovery = neutralRecovery;
            _backstepAfterNeutral = neutralRecovery && backstepAfterNeutral;
        }

        private IEnumerator Start()
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                Finish(false, "Refused: the Editor isolated-save harness is not active.");
                yield break;
            }

            var boss = FindAnyObjectByType<ScrapStormSentinel>();
            var motor = FindAnyObjectByType<SplatMotor>();
            var cameraRig = FindAnyObjectByType<PlatformingCameraRig>();
            var cameraCollision = FindAnyObjectByType<CameraCollision>();
            var camera = Camera.main;
            var respawn = motor != null ? motor.GetComponent<PlayerRespawn>() : null;
            var characterController = motor != null ? motor.GetComponent<CharacterController>() : null;
            _inputReader = motor != null ? motor.GetComponent<SplatInputReader>() : null;

            if (boss == null || motor == null || respawn == null || characterController == null
                || cameraRig == null || cameraCollision == null || camera == null || _inputReader == null)
            {
                Finish(false, "Required scene component missing: "
                    + $"boss={boss != null}, motor={motor != null}, respawn={respawn != null}, "
                    + $"characterController={characterController != null}, cameraRig={cameraRig != null}, "
                    + $"cameraCollision={cameraCollision != null}, mainCamera={camera != null}, inputReader={_inputReader != null}.");
                yield break;
            }

            if (boss.CurrentPhaseForVisuals != 1 || boss.IsDefeatedForDiagnostics
                || boss.CurrentHitsForVisuals != 0)
            {
                Finish(false, $"Expected untouched phase-one Rattle; phase={boss.CurrentPhaseForVisuals}, "
                    + $"hits={boss.CurrentHitsForVisuals}, defeated={boss.IsDefeatedForDiagnostics}.");
                yield break;
            }

            // A fresh session is required. The diagnostic event unlocks the boss's
            // attack loop, but it does not award a player-earned craft or persist it.
            yield return null; // allow scene OnEnable listeners to subscribe first
            if (!TryStageOnSupportedNearTerraceEdge(boss, motor, characterController,
                    out var supportName, out var supportPoint, out var stagingPosition))
            {
                Finish(false, "Could not stage Splat on supported -Z terrace-edge ground within "
                    + $"{StagingRadius:F2}m of Rattle.");
                yield break;
            }

            Physics.SyncTransforms();
            for (var i = 0; i < 12; i++)
            {
                yield return new WaitForFixedUpdate();
                yield return null;
            }

            if (!motor.IsGrounded || !motor.WalkableSupportUnderCapsuleForDiagnostics
                || respawn.IsInvulnerable)
            {
                Finish(false, $"Staging did not settle safely before the attack: pos={motor.transform.position:F3}, "
                    + $"grounded={motor.IsGrounded}, walkable={motor.WalkableSupportUnderCapsuleForDiagnostics}, "
                    + $"invulnerable={respawn.IsInvulnerable}, raySupport={supportName}@{supportPoint:F3}.");
                yield break;
            }

            _report.AppendLine("TEST ONLY: Boing-O-Matic unlock is injected into the isolated fresh save with GameEvents.RaiseBuildCompleted; it was not player-crafted.");
            _report.AppendLine($"TEST ONLY: staged Splat at {stagingPosition:F3} on {supportName} surface {supportPoint:F3}, {Vector3.Distance(new Vector3(stagingPosition.x, 0f, stagingPosition.z), new Vector3(boss.transform.position.x, 0f, boss.transform.position.z)):F2}m radially from Rattle on its -Z side.");
            _report.AppendLine($"Pre-attack: phase={boss.CurrentPhaseForVisuals}, hits={boss.CurrentHitsForVisuals}, player={motor.transform.position:F3}, support={motor.GroundSupportPoint:F3}, cameraArm={cameraRig.CameraArmDistanceForDiagnostics:F2}m, blocker={cameraCollision.LastFinalBlockingColliderNameForDiagnostics}.");
            CapturePeripheralCameraFrame(camera, motor.transform, characterController);
            _report.AppendLine("Pre-attack peripheral camera rays: " + FormatPeripheralCameraSummary());
            Debug.Log("[ArrivalBossImpactProbe] " + _report.ToString().TrimEnd());

            var initialKnockbackCount = respawn.KnockbackEventCountForDiagnostics;
            GameEvents.RaiseBuildCompleted(TestInventionId);
            Debug.Log("[ArrivalBossImpactProbe] TEST ONLY: raised public BuildCompleted event for boing_o_matic; waiting for Rattle's real phase-one slam coroutine and its player knockback event.");

            var attackWait = 0f;
            var previousKnockbackCount = initialKnockbackCount;
            var slamKnockbackCount = initialKnockbackCount;
            while (attackWait < AttackWaitLimit && boss.CurrentPhaseForVisuals == 1
                && !boss.IsDefeatedForDiagnostics)
            {
                attackWait += Time.unscaledDeltaTime;
                yield return null;

                var currentKnockbackCount = respawn.KnockbackEventCountForDiagnostics;
                if (currentKnockbackCount > previousKnockbackCount
                    && boss.SlamImpactWeightForVisuals >= 0.85f)
                {
                    // A count edge observed during the real slam impact weight
                    // distinguishes Rattle's radial hit from an earlier Mite bump.
                    slamKnockbackCount = currentKnockbackCount;
                    break;
                }

                previousKnockbackCount = currentKnockbackCount;
            }

            var observedKnockbackCount = respawn.KnockbackEventCountForDiagnostics;
            if (slamKnockbackCount <= initialKnockbackCount)
            {
                Finish(false, $"No knockback coincident with Rattle's real phase-one slam impact was observed within {AttackWaitLimit:F1}s: "
                    + $"phase={boss.CurrentPhaseForVisuals}, telegraph={boss.SlamTelegraphWeightForVisuals:F2}, "
                    + $"impact={boss.SlamImpactWeightForVisuals:F2}, knockbacks={initialKnockbackCount}->{observedKnockbackCount}, "
                    + $"grounded={motor.IsGrounded}, "
                    + $"distance={Vector3.Distance(motor.transform.position, boss.transform.position):F2}m.");
                yield break;
            }

            var impactStart = Time.unscaledTime;
            var impactPosition = motor.transform.position;
            var impactSpeed = respawn.LastKnockbackSpeedForDiagnostics;
            var observedHits = boss.CurrentHitsForVisuals;
            var guideActiveBeforeMove = cameraRig.GuideActiveForDiagnostics;
            var guideReturnPendingBeforeMove = cameraRig.GuideReturnPendingForDiagnostics;
            var guideYawBeforeMove = cameraRig.GuideReturnYawForDiagnostics;
            var orbitYawBeforeMove = cameraRig.YawForDiagnostics;
            var firstMoveObserved = false;
            var firstMoveOrbitYawDelta = 0f;
            var neutralEndPosition = impactPosition;
            var neutralEndCaptured = false;
            var traceDuration = _neutralRecovery
                ? NeutralRecoveryDuration + (_backstepAfterNeutral ? BackstepRecoveryDuration : 0f)
                : ImpactTraceDuration;
            var recoveryMode = !_neutralRecovery ? "forward-W" : _backstepAfterNeutral
                ? "neutral-1s-then-backstep-S-0.35s" : "neutral-1s";
            if (_neutralRecovery)
            {
                // The test-only SplatInputReader override avoids pretending that a
                // synthetic Keyboard is paired with the active player's action map.
                // The production motor and camera still consume the normal Move value.
                _inputReader.DebugSetMove(Vector2.zero);
                Debug.Log("[ArrivalBossImpactProbe] TEST ONLY: observing neutral recovery with zero Move input."
                    + (_backstepAfterNeutral ? " A 0.35s down-input backstep follows the neutral second." : string.Empty));
            }
            else
            {
                Debug.Log("[ArrivalBossImpactProbe] TEST ONLY: driving SplatInputReader.DebugSetMove(Vector2.up) for the camera recovery trace; this does not test keyboard bindings.");
            }
            Debug.Log($"[ArrivalBossImpactProbe][Impact] Real Rattle knockback observed: count={initialKnockbackCount}->{observedKnockbackCount}, "
                + $"phase={boss.CurrentPhaseForVisuals}, hits={observedHits}, speed={impactSpeed:F2}m/s, "
                + $"start={impactPosition:F3}, playerInvulnerable={respawn.IsInvulnerable}, "
                + $"guideActive={guideActiveBeforeMove}, guideReturnPending={guideReturnPendingBeforeMove}, "
                + $"orbitYaw={orbitYawBeforeMove:F1}deg, cachedReturnYaw={guideYawBeforeMove:F1}deg. "
                + $"recoveryMode={recoveryMode}, traceDuration={traceDuration:F2}s.");

            var sampleIndex = 0;
            var nextPeripheralCameraSampleAt = 0f;
            while (Time.unscaledTime - impactStart <= traceDuration)
            {
                var elapsed = Time.unscaledTime - impactStart;
                if (elapsed >= nextPeripheralCameraSampleAt)
                {
                    CapturePeripheralCameraFrame(camera, motor.transform, characterController);
                    nextPeripheralCameraSampleAt = elapsed + PeripheralCameraSampleInterval;
                }

                var inBackstep = _neutralRecovery && _backstepAfterNeutral
                    && elapsed >= NeutralRecoveryDuration;
                if (_neutralRecovery)
                {
                    // The first second is deliberately input-free. Only the optional
                    // post-neutral phase applies a short test-only down-input backstep.
                    _inputReader.DebugSetMove(inBackstep ? Vector2.down : Vector2.zero);
                }
                else
                {
                    _inputReader.DebugSetMove(Vector2.up);
                }

                if (_neutralRecovery && !neutralEndCaptured && elapsed >= NeutralRecoveryDuration)
                {
                    neutralEndPosition = motor.transform.position;
                    neutralEndCaptured = true;
                }

                if (!firstMoveObserved && !_neutralRecovery && _inputReader.Move.sqrMagnitude >= 0.04f)
                {
                    firstMoveOrbitYawDelta = Mathf.Abs(Mathf.DeltaAngle(orbitYawBeforeMove,
                        cameraRig.YawForDiagnostics));
                    firstMoveObserved = true;
                    Debug.Log($"[ArrivalBossImpactProbe][FirstMove] guideWasActive={guideActiveBeforeMove}, "
                        + $"guideReturnWasPending={guideReturnPendingBeforeMove}, "
                        + $"guideActiveNow={cameraRig.GuideActiveForDiagnostics}, "
                        + $"guideReturnPendingNow={cameraRig.GuideReturnPendingForDiagnostics}, "
                        + $"cachedReturnYaw={guideYawBeforeMove:F1}deg, "
                        + $"orbitYaw={orbitYawBeforeMove:F1}->{cameraRig.YawForDiagnostics:F1}deg, "
                        + $"firstFrameYawDelta={firstMoveOrbitYawDelta:F1}deg.");
                }

                var viewport = camera.WorldToViewportPoint(characterController.bounds.center);
                var inFrame = viewport.z > 0f && viewport.x >= 0f && viewport.x <= 1f
                    && viewport.y >= 0f && viewport.y <= 1f;
                var hasSupportRay = Physics.Raycast(characterController.bounds.center + Vector3.up * 0.1f,
                    Vector3.down, out var supportHit, characterController.height * 0.5f + 0.75f,
                    motor.GroundSupportMask, QueryTriggerInteraction.Ignore);
                var supportRayText = hasSupportRay
                    ? supportHit.collider.name + "@" + supportHit.point.ToString("F2")
                    : "none";
                var finalBlocker = cameraCollision.LastFinalBlockingColliderNameForDiagnostics;
                if (string.IsNullOrEmpty(finalBlocker)) finalBlocker = "none";

                var recoveryStage = !_neutralRecovery ? "forward-test-Move" : inBackstep ? "backstep-test-Move" : "neutral";
                Debug.Log($"[ArrivalBossImpactProbe][Sample {sampleIndex:D2}] "
                    + $"t={elapsed:F3}s, stage={recoveryStage}, player={motor.transform.position:F3}, "
                    + $"delta={Vector3.Distance(impactPosition, motor.transform.position):F2}m, "
                    + $"planarVel={motor.PlanarVelocity:F2}m/s, verticalVel={motor.VerticalVelocity:F2}m/s, "
                    + $"grounded={motor.IsGrounded}, walkable={motor.WalkableSupportUnderCapsuleForDiagnostics}, "
                    + $"supportPoint={motor.GroundSupportPoint:F2}, supportRay={supportRayText}, "
                    + $"knockbacks={respawn.KnockbackEventCountForDiagnostics}, "
                    + $"lastKnockbackSpeed={respawn.LastKnockbackSpeedForDiagnostics:F2}m/s, "
                    + $"bossPhase={boss.CurrentPhaseForVisuals}, bossHits={boss.CurrentHitsForVisuals}, "
                    + $"telegraph={boss.SlamTelegraphWeightForVisuals:F2}, slamImpact={boss.SlamImpactWeightForVisuals:F2}, "
                    + $"moveAction={_inputReader.Move:F2}, orbitYaw={cameraRig.YawForDiagnostics:F1}deg, "
                    + $"guideActive={cameraRig.GuideActiveForDiagnostics}, guideReturnPending={cameraRig.GuideReturnPendingForDiagnostics}, "
                    + $"cameraYaw={camera.transform.eulerAngles.y:F1}deg, "
                    + $"cameraPos={camera.transform.position:F2}, cameraArm={cameraRig.CameraArmDistanceForDiagnostics:F2}m, finalBlocker={finalBlocker}, "
                    + $"blockerDistance={cameraCollision.LastFinalResolvedDistanceForDiagnostics:F2}m, "
                    + $"viewport=({viewport.x:F2},{viewport.y:F2},{viewport.z:F2}), inFrame={inFrame}, "
                    + $"invulnerable={respawn.IsInvulnerable}.");

                sampleIndex++;
                yield return null;
            }

            var finalPosition = motor.transform.position;
            if (_neutralRecovery && !neutralEndCaptured)
            {
                neutralEndPosition = finalPosition;
            }
            var displacement = Vector3.Distance(impactPosition, finalPosition);
            var neutralDisplacement = Vector3.Distance(impactPosition, neutralEndPosition);
            var backstepDisplacement = _backstepAfterNeutral
                ? Vector3.Distance(neutralEndPosition, finalPosition)
                : 0f;
            var finalViewport = camera.WorldToViewportPoint(characterController.bounds.center);
            var finalInFrame = finalViewport.z > 0f && finalViewport.x >= 0f && finalViewport.x <= 1f
                && finalViewport.y >= 0f && finalViewport.y <= 1f;
            var finalSupport = motor.IsGrounded && motor.WalkableSupportUnderCapsuleForDiagnostics;
            var guideYawCheckApplies = !_neutralRecovery
                && (guideActiveBeforeMove || guideReturnPendingBeforeMove);
            var guideYawCheckPassed = !guideYawCheckApplies
                || (firstMoveObserved && firstMoveOrbitYawDelta <= 10f);
            var summary = $"Real phase-one Rattle SlamCycle measured for {Time.unscaledTime - impactStart:F2}s, recoveryMode={recoveryMode}: "
                + $"knockbackCount={initialKnockbackCount}->{respawn.KnockbackEventCountForDiagnostics}, "
                + $"speed={impactSpeed:F2}m/s, displacement={displacement:F2}m, "
                + $"neutralDisplacement={neutralDisplacement:F2}m, "
                + $"backstepDisplacement={backstepDisplacement:F2}m, "
                + $"player={impactPosition:F3}->{finalPosition:F3}, groundedAndWalkableAtEnd={finalSupport}, "
                + $"moveAction={_inputReader.Move:F2}, cameraYaw={camera.transform.eulerAngles.y:F1}deg, "
                + $"guideBeforeMove={guideActiveBeforeMove}/{guideReturnPendingBeforeMove}, "
                + $"firstMoveOrbitYawDelta={(firstMoveObserved ? firstMoveOrbitYawDelta.ToString("F1") + "deg" : "unobserved")}, "
                + $"guidedYawRegression={(guideYawCheckApplies ? (guideYawCheckPassed ? "PASS" : "FAIL") : "not-applicable")}, "
                + $"cameraPos={camera.transform.position:F2}, "
                + $"cameraArm={cameraRig.CameraArmDistanceForDiagnostics:F2}m, "
                + $"finalBlocker={cameraCollision.LastFinalBlockingColliderNameForDiagnostics}, "
                + $"viewport=({finalViewport.x:F2},{finalViewport.y:F2},{finalViewport.z:F2}), inFrame={finalInFrame}, "
                + $"bossPhase={boss.CurrentPhaseForVisuals}, bossHits={boss.CurrentHitsForVisuals} (unchanged expected {observedHits}).";
            _report.AppendLine(summary);
            _report.AppendLine("Peripheral camera rays (each ray is capped at Splat's camera-depth plane): "
                + FormatPeripheralCameraSummary());
            Debug.Log("[ArrivalBossImpactProbe] " + summary);

            // Keep the measured boss impact visible even when the guide-cancel
            // regression fails; the isolated harness reports the exact yaw trace.
            Finish(guideYawCheckPassed, _report.ToString());
        }

        private void CapturePeripheralCameraFrame(Camera camera, Transform followTarget,
            CharacterController characterController)
        {
            if (camera == null || followTarget == null || characterController == null)
            {
                return;
            }

            var targetPoint = characterController.bounds.center;
            var cameraForward = camera.transform.forward;
            _peripheralCameraFrameSamples++;
            for (var sampleIndex = 0; sampleIndex < PeripheralViewportSamples.Length; sampleIndex++)
            {
                var viewport = PeripheralViewportSamples[sampleIndex];
                var ray = camera.ViewportPointToRay(new Vector3(viewport.x, viewport.y, 0f));
                var denominator = Vector3.Dot(ray.direction, cameraForward);
                if (denominator <= 0.001f)
                {
                    continue;
                }

                // Stop at the plane through Splat perpendicular to the camera's
                // forward axis. Hits behind that plane cannot be foreground cover
                // for the player's current view.
                var targetPlaneDepth = Vector3.Dot(targetPoint - ray.origin, cameraForward);
                var maxDistance = targetPlaneDepth / denominator;
                if (maxDistance <= 0.05f)
                {
                    continue;
                }

                var hits = Physics.RaycastAll(ray, maxDistance, ~0, QueryTriggerInteraction.Collide);
                var nearest = default(RaycastHit);
                var nearestDistance = float.PositiveInfinity;
                for (var hitIndex = 0; hitIndex < hits.Length; hitIndex++)
                {
                    var collider = hits[hitIndex].collider;
                    if (collider == null
                        || collider.GetComponentInParent<SplatMotor>() != null
                        || collider == characterController
                        || CameraCastIgnore.IsIgnored(collider)
                        || (collider.isTrigger && collider.gameObject.layer != 31
                            && collider.GetComponentInParent<CameraOcclusionFadeTarget>() == null))
                    {
                        continue;
                    }

                    if (hits[hitIndex].distance < nearestDistance)
                    {
                        nearest = hits[hitIndex];
                        nearestDistance = hits[hitIndex].distance;
                    }
                }

                if (nearest.collider == null)
                {
                    continue;
                }

                var label = PeripheralViewportLabel(sampleIndex);
                var key = label + "|" + nearest.collider.GetEntityId();
                if (!_peripheralBlockers.TryGetValue(key, out var blocker))
                {
                    blocker = new PeripheralBlockerSummary
                    {
                        label = label,
                        colliderName = nearest.collider.name,
                        rendererName = "none",
                        hasExplicitFadeTarget = nearest.collider.GetComponentInParent<CameraOcclusionFadeTarget>() != null,
                        isCameraFadeProxy = nearest.collider.gameObject.layer == 31 && nearest.collider.isTrigger,
                        layer = nearest.collider.gameObject.layer
                    };
                    _peripheralBlockers.Add(key, blocker);
                }

                blocker.samples++;
                blocker.nearestDistance = Mathf.Min(blocker.nearestDistance, nearestDistance);
                var renderer = nearest.collider.GetComponentInParent<Renderer>();
                if (renderer == null)
                {
                    renderer = nearest.collider.GetComponentInChildren<Renderer>(true);
                }

                if (renderer != null)
                {
                    blocker.rendererName = renderer.name;
                    var coverage = ProjectRendererBounds(camera, renderer.bounds, out var bounds);
                    if (coverage >= blocker.largestViewportCoverage)
                    {
                        blocker.largestViewportCoverage = coverage;
                        blocker.latestViewportBounds = bounds;
                    }
                }
            }
        }

        private string FormatPeripheralCameraSummary()
        {
            if (_peripheralBlockers.Count == 0)
            {
                return $"frames={_peripheralCameraFrameSamples}, foreground blockers=none on {PeripheralViewportSamples.Length} sampled edge rays";
            }

            var report = new StringBuilder(512);
            report.Append($"frames={_peripheralCameraFrameSamples}, ");
            var first = true;
            foreach (var entry in _peripheralBlockers.Values)
            {
                if (!first)
                {
                    report.Append("; ");
                }

                first = false;
                var blocker = entry;
                report.Append($"{blocker.label}={blocker.colliderName} ({blocker.samples} samples, nearest={blocker.nearestDistance:F2}m, ");
                report.Append($"renderer={blocker.rendererName}, rect=({blocker.latestViewportBounds.xMin:F2},{blocker.latestViewportBounds.yMin:F2}..{blocker.latestViewportBounds.xMax:F2},{blocker.latestViewportBounds.yMax:F2}), ");
                report.Append($"coverage={blocker.largestViewportCoverage:P0}, layer={blocker.layer}, cameraFadeProxy={blocker.isCameraFadeProxy}, explicitFadeTarget={blocker.hasExplicitFadeTarget})");
            }

            return report.ToString();
        }

        private static float ProjectRendererBounds(Camera camera, Bounds bounds, out Rect viewportBounds)
        {
            viewportBounds = new Rect();
            var minX = float.PositiveInfinity;
            var minY = float.PositiveInfinity;
            var maxX = float.NegativeInfinity;
            var maxY = float.NegativeInfinity;
            var anyVisibleCorner = false;

            for (var corner = 0; corner < 8; corner++)
            {
                var world = new Vector3(
                    (corner & 1) == 0 ? bounds.min.x : bounds.max.x,
                    (corner & 2) == 0 ? bounds.min.y : bounds.max.y,
                    (corner & 4) == 0 ? bounds.min.z : bounds.max.z);
                var projected = camera.WorldToViewportPoint(world);
                if (projected.z <= 0f)
                {
                    continue;
                }

                anyVisibleCorner = true;
                minX = Mathf.Min(minX, projected.x);
                minY = Mathf.Min(minY, projected.y);
                maxX = Mathf.Max(maxX, projected.x);
                maxY = Mathf.Max(maxY, projected.y);
            }

            if (!anyVisibleCorner)
            {
                return 0f;
            }

            var clippedMinX = Mathf.Clamp01(minX);
            var clippedMinY = Mathf.Clamp01(minY);
            var clippedMaxX = Mathf.Clamp01(maxX);
            var clippedMaxY = Mathf.Clamp01(maxY);
            viewportBounds = Rect.MinMaxRect(clippedMinX, clippedMinY, clippedMaxX, clippedMaxY);
            return Mathf.Max(0f, viewportBounds.width) * Mathf.Max(0f, viewportBounds.height);
        }

        private static string PeripheralViewportLabel(int sampleIndex)
        {
            return sampleIndex switch
            {
                0 => "left-mid",
                1 => "right-mid",
                2 => "top-mid",
                3 => "bottom-mid",
                4 => "bottom-left",
                5 => "bottom-right",
                _ => "unknown"
            };
        }

        private static bool TryStageOnSupportedNearTerraceEdge(ScrapStormSentinel boss,
            SplatMotor motor, CharacterController characterController, out string supportName,
            out Vector3 supportPoint, out Vector3 stagingPosition)
        {
            supportName = string.Empty;
            supportPoint = Vector3.zero;
            stagingPosition = Vector3.zero;
            var direction = Vector3.back;
            var testRadius = StagingRadius;
            var sample = boss.transform.position + direction * testRadius;
            var rayOrigin = new Vector3(sample.x, boss.transform.position.y + 12f, sample.z);
            if (!Physics.Raycast(rayOrigin, Vector3.down, out var hit, 30f,
                    motor.GroundSupportMask, QueryTriggerInteraction.Ignore)
                || Vector3.Dot(hit.normal, Vector3.up) < 0.65f)
            {
                return false;
            }

            var rootToFeet = motor.transform.position.y - characterController.bounds.min.y;
            stagingPosition = new Vector3(sample.x, hit.point.y + rootToFeet, sample.z);
            supportName = hit.collider.name;
            supportPoint = hit.point;

            // This direct transform placement is isolated test setup only. The
            // following impact is delivered by Rattle's normal enabled attack AI.
            var wasEnabled = characterController.enabled;
            characterController.enabled = false;
            motor.transform.position = stagingPosition;
            characterController.enabled = wasEnabled;
            return wasEnabled;
        }

        private void Finish(bool pass, string report)
        {
            ClearTestMoveOverride();
            var prefix = pass ? "[ArrivalBossImpactProbe] MEASURED" : "[ArrivalBossImpactProbe] FAILED";
            if (pass) Debug.Log(prefix + "\n" + report);
            else Debug.LogError(prefix + "\n" + report);
            ArrivalPlayModeSmokeBridge.NotifyFinished(pass, report);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            ClearTestMoveOverride();
        }

        private void ClearTestMoveOverride()
        {
            if (_inputReader != null) _inputReader.DebugClear();
        }
    }
}
#endif
