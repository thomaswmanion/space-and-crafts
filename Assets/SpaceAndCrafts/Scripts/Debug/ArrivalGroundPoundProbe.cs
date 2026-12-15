#if UNITY_EDITOR
using System.Collections;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace SpaceAndCrafts.DebugTools
{
    /// <summary>
    /// Isolated acceptance probe for the shipped S+Space ground-pound action and
    /// exposed Rattle relay trigger. Only save unlock and player staging are test
    /// setup; jump, pound, trigger contact, and boss hit use normal game systems.
    /// </summary>
    public sealed class ArrivalGroundPoundProbe : MonoBehaviour
    {
        private const string TestInventionId = "boing_o_matic";
        private const float ExposureWaitLimit = 14f;
        private const float HitWaitLimit = 1.75f;
        private const float LandingRecoveryWaitLimit = 3f;
        private const float StagingRadius = 2.8f;

        private Keyboard _keyboard;
        private UpwardContactProbe _upwardContactProbe;
        private bool _finished;
        private bool _listeningForRespawn;
        private int _respawnEvents;

        private IEnumerator Start()
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                Finish(false, "Refused: isolated fresh-save harness is not active.");
                yield break;
            }

            var boss = FindAnyObjectByType<ScrapStormSentinel>();
            var weakPoint = boss != null ? boss.GetComponentInChildren<BossWeakPoint>(true) : null;
            var motor = FindAnyObjectByType<SplatMotor>();
            var controller = motor != null ? motor.GetComponent<CharacterController>() : null;
            var input = motor != null ? motor.GetComponent<SplatInputReader>() : null;
            var respawn = motor != null ? motor.GetComponent<PlayerRespawn>() : null;
            if (boss == null || weakPoint == null || motor == null || controller == null || input == null || respawn == null
                || weakPoint.GetComponentInParent<ScrapStormSentinel>() != boss)
            {
                Finish(false, $"Required Arrival components missing or mismatched: boss={boss != null}, "
                    + $"relay={weakPoint != null}, motor={motor != null}, capsule={controller != null}, input={input != null}, respawn={respawn != null}.");
                yield break;
            }

            GameEvents.PlayerRespawned += OnPlayerRespawned;
            _listeningForRespawn = true;

            _keyboard = InputSystem.AddDevice<Keyboard>();
            if (_keyboard == null)
            {
                Finish(false, "Could not create isolated probe keyboard; no debug-input fallback was used.");
                yield break;
            }

            if (boss.CurrentHitsForVisuals != 0 || boss.IsDefeatedForDiagnostics)
            {
                Finish(false, $"Expected untouched boss; hits={boss.CurrentHitsForVisuals}, defeated={boss.IsDefeatedForDiagnostics}.");
                yield break;
            }

            _upwardContactProbe = motor.GetComponent<UpwardContactProbe>();
            if (_upwardContactProbe == null)
            {
                _upwardContactProbe = motor.gameObject.AddComponent<UpwardContactProbe>();
            }
            _upwardContactProbe.ResetContacts();

            // Let all scene subscribers register before injecting the isolated
            // invention-unlock event. This does not award or persist a crafted item.
            yield return null;
            if (!TryStageSupported(motor, controller, boss.transform.position - boss.transform.forward * 7f,
                    out var farSupport))
            {
                Finish(false, "Could not stage on walkable land outside Rattle's slam radius.");
                yield break;
            }
            Physics.SyncTransforms();
            yield return Settle(motor, 6);
            if (!motor.IsGrounded || !motor.WalkableSupportUnderCapsuleForDiagnostics)
            {
                Finish(false, $"Far staging failed support: pos={motor.transform.position:F2}, grounded={motor.IsGrounded}, support={farSupport}.");
                yield break;
            }

            // Establish an unoccluded normal-jump baseline on the same walkable
            // support, before moving into the boss's body space. This separates
            // authored jump height from any ceiling/body collision at the relay.
            var baselineStartY = motor.transform.position.y;
            var baselinePeakRise = 0f;
            var baselineElapsed = 0f;
            var baselineJumpDetected = false;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Space));
            yield return null;
            baselineJumpDetected = !motor.IsGrounded && motor.VerticalVelocity > 0f;
            while (baselineElapsed < 1.25f && !motor.IsGrounded)
            {
                baselinePeakRise = Mathf.Max(baselinePeakRise, motor.transform.position.y - baselineStartY);
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Space));
                baselineElapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            baselinePeakRise = Mathf.Max(baselinePeakRise, motor.transform.position.y - baselineStartY);
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return Settle(motor, 2);
            var baselineRecovered = motor.IsGrounded && motor.WalkableSupportUnderCapsuleForDiagnostics;
            Debug.Log($"[ArrivalGroundPoundProbe] Open-ground jump baseline: detected={baselineJumpDetected}, peakRise={baselinePeakRise:F2}m/{baselineElapsed:F2}s, expectedSetting={motor.EstimatedJumpFlightSeconds:F2}s flight, recovered={baselineRecovered}, support={farSupport}, position={motor.transform.position:F2}.");
            if (!baselineRecovered)
            {
                Finish(false, $"Open-ground jump baseline did not land safely: detected={baselineJumpDetected}, peakRise={baselinePeakRise:F2}m, grounded={motor.IsGrounded}, walkable={motor.WalkableSupportUnderCapsuleForDiagnostics}.");
                yield break;
            }

            GameEvents.RaiseBuildCompleted(TestInventionId);
            Debug.Log($"[ArrivalGroundPoundProbe] TEST ONLY: isolated Boing unlock injected; Splat staged at {motor.transform.position:F2} on {farSupport}; waiting for the real Rattle exposure cycle.");
            var exposureWait = 0f;
            while (exposureWait < ExposureWaitLimit && !weakPoint.IsExposed
                   && !boss.IsDefeatedForDiagnostics)
            {
                exposureWait += Time.unscaledDeltaTime;
                yield return null;
            }

            if (!weakPoint.IsExposed)
            {
                Finish(false, $"Rattle did not expose its real relay within {exposureWait:F2}s; phase={boss.CurrentPhaseForVisuals}, hits={boss.CurrentHitsForVisuals}.");
                yield break;
            }

            // Stage on the outer front side of the relay. The paired test must
            // begin its approach in the air so it never starts with a close,
            // boss-adjacent jump clearance setup.
            var nearPoint = boss.transform.position + boss.transform.forward * StagingRadius;
            if (!TryStageSupported(motor, controller, nearPoint, out var nearSupport))
            {
                Finish(false, $"Relay opened, but no walkable front-side staging point was found ({nearPoint:F2}).");
                yield break;
            }
            Physics.SyncTransforms();
            yield return Settle(motor, 4);
            if (!weakPoint.IsExposed || !motor.IsGrounded || !motor.WalkableSupportUnderCapsuleForDiagnostics)
            {
                Finish(false, $"Near staging did not settle during exposure: relayOpen={weakPoint.IsExposed}, grounded={motor.IsGrounded}, support={motor.WalkableSupportUnderCapsuleForDiagnostics}, position={motor.transform.position:F2}, requested={nearPoint:F2}, boss={boss.transform.position:F2}/{boss.transform.forward:F2}, relay={weakPoint.transform.position:F2}, bossDistance={Vector3.Distance(motor.transform.position, boss.transform.position):F2}m, knockbacks={respawn.KnockbackEventCountForDiagnostics}, phase={boss.CurrentPhaseForVisuals}, hits={boss.CurrentHitsForVisuals}, ground={nearSupport}.");
                yield break;
            }

            var initialHits = boss.CurrentHitsForVisuals;
            var startPosition = motor.transform.position;
            var startY = startPosition.y;
            var outerRelayGap = HorizontalDistance(startPosition, weakPoint.transform.position);
            if (outerRelayGap <= 1.2f)
            {
                Finish(false, $"Front-side stage was already inside pound range: relayGap={outerRelayGap:F2}m, position={startPosition:F2}, support={nearSupport}.");
                yield break;
            }

            var jumpDetected = false;
            var collisionFlagAboveFrames = 0;
            var upwardContactCountAtApproach = _upwardContactProbe.UpwardContactCount;
            var nearPeakVelocity = motor.VerticalVelocity;
            var approachFrames = 0;
            var approachTargetGap = 1.2f;
            var minRelayGapDuringJump = outerRelayGap;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Space));
            yield return null;
            jumpDetected = !motor.IsGrounded && motor.VerticalVelocity > 0f;

            var nearPeakRise = 0f;
            nearPeakRise = Mathf.Max(nearPeakRise, motor.transform.position.y - startY);
            nearPeakVelocity = Mathf.Max(nearPeakVelocity, motor.VerticalVelocity);
            // Keep Space held after takeoff while S moves Splat in the air. The
            // pound is issued only after the relay enters the prior successful
            // 1.2 m strike range; this avoids a grounded walk into point-blank
            // clearance and preserves a separate fresh S+Space edge.
            while (approachFrames < 40 && !motor.IsGrounded
                   && HorizontalDistance(motor.transform.position, weakPoint.transform.position) > approachTargetGap
                   && boss.CurrentHitsForVisuals == initialHits)
            {
                nearPeakRise = Mathf.Max(nearPeakRise, motor.transform.position.y - startY);
                nearPeakVelocity = Mathf.Max(nearPeakVelocity, motor.VerticalVelocity);
                minRelayGapDuringJump = Mathf.Min(minRelayGapDuringJump,
                    HorizontalDistance(motor.transform.position, weakPoint.transform.position));
                if ((controller.collisionFlags & CollisionFlags.Above) != 0)
                {
                    collisionFlagAboveFrames++;
                }
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.S, Key.Space));
                approachFrames++;
                yield return null;
            }

            var jumpHeight = motor.transform.position.y - startY;
            nearPeakRise = Mathf.Max(nearPeakRise, jumpHeight);
            minRelayGapDuringJump = Mathf.Min(minRelayGapDuringJump,
                HorizontalDistance(motor.transform.position, weakPoint.transform.position));
            var hitsBeforePound = boss.CurrentHitsForVisuals;
            // Release Jump for exactly one input update while keeping S held,
            // then send the separate fresh S+Space chord through the real map.
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.S));
            yield return null;
            var released = !input.JumpHeld;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.S, Key.Space));
            yield return null;
            var observedMove = input.Move;
            var observedJumpEdge = input.JumpPressedThisFrame;
            var poundStarted = motor.IsGroundPounding;
            Debug.Log($"[ArrivalGroundPoundProbe] Input edge: outerRelayGap={outerRelayGap:F2}m, jumpDetected={jumpDetected}, nearPeakRise={nearPeakRise:F2}m/endRise={jumpHeight:F2}m/{approachFrames} approach frames, peakUpVelocity={nearPeakVelocity:F2}m/s, minGapInAir={minRelayGapDuringJump:F2}m, hitsBeforePound={hitsBeforePound}, ceilingFlagFrames={collisionFlagAboveFrames}, upwardContacts={_upwardContactProbe.UpwardContactCount - upwardContactCountAtApproach}:{_upwardContactProbe.LastColliderName}, spaceReleased={released}, SMove={observedMove.y:F2}, freshSpace={observedJumpEdge}, motorGroundPounding={poundStarted}, relayGap={HorizontalDistance(motor.transform.position, weakPoint.transform.position):F2}m, hits={initialHits}->{boss.CurrentHitsForVisuals}.");

            var hitWait = 0f;
            while (hitWait < HitWaitLimit && boss.CurrentHitsForVisuals == initialHits
                   && !motor.IsGrounded)
            {
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.S));
                hitWait += Time.unscaledDeltaTime;
                yield return null;
            }

            var hitDelta = boss.CurrentHitsForVisuals - initialHits;
            var playerAtHit = motor.transform.position;
            var knockbacksAtHit = respawn.KnockbackEventCountForDiagnostics;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            var recoveryWait = 0f;
            while (recoveryWait < LandingRecoveryWaitLimit
                   && (!motor.IsGrounded || !motor.WalkableSupportUnderCapsuleForDiagnostics))
            {
                recoveryWait += Time.unscaledDeltaTime;
                yield return null;
            }

            var recoveredGrounded = motor.IsGrounded;
            var recoveredWalkable = motor.WalkableSupportUnderCapsuleForDiagnostics;
            var recoveryPosition = motor.transform.position;
            var finalKnockbackCount = respawn.KnockbackEventCountForDiagnostics;
            var summary = $"Production outer-stage S+Space relay check: openGroundPeakRise={baselinePeakRise:F2}m, "
                + $"outerRelayGap={outerRelayGap:F2}m, jumped={jumpDetected}, bossApproachPeakRise={nearPeakRise:F2}m/endRise={jumpHeight:F2}m/{approachFrames} approach frames, "
                + $"peakUpVelocity={nearPeakVelocity:F2}m/s, minGapInAir={minRelayGapDuringJump:F2}m, hitsBeforePound={hitsBeforePound}, "
                + $"ceilingFlagFrames={collisionFlagAboveFrames}, upwardContacts={_upwardContactProbe.UpwardContactCount - upwardContactCountAtApproach}:{_upwardContactProbe.LastColliderName}, "
                + $"SMove={observedMove.y:F2}, freshSpace={observedJumpEdge}, poundStarted={poundStarted}, "
                + $"hitCount={initialHits}->{boss.CurrentHitsForVisuals}, phase={boss.CurrentPhaseForVisuals}, "
                + $"player={startPosition:F2}->hit:{playerAtHit:F2}->recovery:{recoveryPosition:F2}, "
                + $"groundedApproach=0m, "
                + $"groundedWalkableAfterHit={recoveredGrounded}/{recoveredWalkable}, "
                + $"knockbacks={knockbacksAtHit}->{finalKnockbackCount}, respawnEvents={_respawnEvents}, "
                + $"invulnerableAtEnd={respawn.IsInvulnerable}, checkpoint={respawn.CheckpointPosition:F2}, exposureWait={exposureWait:F2}s, "
                + $"descentWait={hitWait:F2}s, landingRecoveryWait={recoveryWait:F2}s, "
                + $"stagedSupport={nearSupport}, relayStillOpen={weakPoint.IsExposed}.";
            var passed = jumpDetected && nearPeakRise > 1f && released && observedMove.y < -0.45f
                && observedJumpEdge && poundStarted && hitDelta == 1
                && recoveredGrounded && recoveredWalkable;
            Finish(passed, summary);
        }

        private static IEnumerator Settle(SplatMotor motor, int frames)
        {
            for (var i = 0; i < frames; i++)
            {
                yield return new WaitForFixedUpdate();
                yield return null;
            }
        }

        private static bool TryStageSupported(SplatMotor motor, CharacterController controller,
            Vector3 requestedPosition, out string supportName)
        {
            supportName = string.Empty;
            var groundMask = motor.GroundSupportMask;
            var rootToFeet = motor.transform.position.y - controller.bounds.min.y;
            var ray = new Vector3(requestedPosition.x, requestedPosition.y + 12f, requestedPosition.z);
            if (!Physics.Raycast(ray, Vector3.down, out var hit, 30f, groundMask,
                    QueryTriggerInteraction.Ignore) || Vector3.Dot(hit.normal, Vector3.up) < 0.65f)
            {
                return false;
            }

            var position = new Vector3(requestedPosition.x, hit.point.y + rootToFeet, requestedPosition.z);
            var wasEnabled = controller.enabled;
            controller.enabled = false;
            motor.transform.position = position;
            controller.enabled = wasEnabled;
            motor.HardResetState();
            supportName = hit.collider.name;
            return wasEnabled;
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        private void Finish(bool pass, string summary)
        {
            if (_finished) return;
            _finished = true;
            StopRespawnListener();
            if (_keyboard != null)
            {
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
                InputSystem.RemoveDevice(_keyboard);
                _keyboard = null;
            }
            if (_upwardContactProbe != null)
            {
                Destroy(_upwardContactProbe);
                _upwardContactProbe = null;
            }

            var label = pass ? "PASS" : "FAIL";
            Debug.Log($"[ArrivalGroundPoundProbe] {label}: {summary}");
            ArrivalPlayModeSmokeBridge.NotifyFinished(pass, summary);
            Destroy(this);
        }

        private void OnDestroy()
        {
            StopRespawnListener();
            if (_keyboard != null)
            {
                InputSystem.RemoveDevice(_keyboard);
                _keyboard = null;
            }
        }

        private void OnPlayerRespawned() => _respawnEvents++;

        private sealed class UpwardContactProbe : MonoBehaviour
        {
            public int UpwardContactCount { get; private set; }
            public string LastColliderName { get; private set; } = "none";

            public void ResetContacts()
            {
                UpwardContactCount = 0;
                LastColliderName = "none";
            }

            private void OnControllerColliderHit(ControllerColliderHit hit)
            {
                if (hit.moveDirection.y <= 0.01f) return;
                UpwardContactCount++;
                LastColliderName = hit.collider != null ? hit.collider.name : "unknown";
            }
        }

        private void StopRespawnListener()
        {
            if (!_listeningForRespawn) return;
            GameEvents.PlayerRespawned -= OnPlayerRespawned;
            _listeningForRespawn = false;
        }
    }
}
#endif
