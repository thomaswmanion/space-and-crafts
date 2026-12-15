#if UNITY_EDITOR
using System.Collections;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.DebugTools
{
    /// <summary>
    /// Isolated Arrival acceptance probe for the real Gulch Boing pad shortcut.
    /// Only the fresh-save unlock and Splat staging are test setup; pad interaction,
    /// launch, exposed relay contact, boss hit and landing use production systems.
    /// </summary>
    public sealed class ArrivalGulchBoingRelayProbe : MonoBehaviour
    {
        private const string TestInventionId = "boing_o_matic";
        private const string ExpectedCue = "RATTLE · RELAY OPEN — JUMP/STOMP";
        private const string GulchPadName = "TEMP_ART_GulchBoingOMatic";
        private const float ExposureWaitLimit = 14f;
        private const float FlightWaitLimit = 4f;
        private const float LandingWaitLimit = 3f;
        private const float RelayNearRadius = 2.8f;

        private bool _finished;
        private bool _listening;
        private bool _expectedCueSeen;
        private bool _expectedCueDuringExposure;
        private string _cueMessage = "none";
        private int _cuePriority;
        private float _cueDuration;
        private int _expectedCuePriority;
        private float _expectedCueDuration;

        private IEnumerator Start()
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                Finish(false, "Refused: isolated fresh-save harness is not active.");
                yield break;
            }

            var boss = FindAnyObjectByType<ScrapStormSentinel>();
            var relay = boss != null ? boss.GetComponentInChildren<BossWeakPoint>(true) : null;
            var motor = FindAnyObjectByType<SplatMotor>();
            var controller = motor != null ? motor.GetComponent<CharacterController>() : null;
            var pad = FindGulchPad();
            if (boss == null || relay == null || motor == null || controller == null || pad == null
                || relay.GetComponentInParent<ScrapStormSentinel>() != boss)
            {
                Finish(false, $"Required Arrival components missing or mismatched: boss={boss != null}, relay={relay != null}, "
                    + $"motor={motor != null}, capsule={controller != null}, GulchPad={pad != null}.");
                yield break;
            }

            if (boss.CurrentHitsForVisuals != 0 || boss.IsDefeatedForDiagnostics)
            {
                Finish(false, $"Expected untouched Rattle; hits={boss.CurrentHitsForVisuals}, defeated={boss.IsDefeatedForDiagnostics}.");
                yield break;
            }

            GameEvents.CombatThreatCueRequested += OnThreatCue;
            GameEvents.InventionUsed += OnInventionUsed;
            _listening = true;

            if (!TryStageSupported(motor, controller, pad.transform.position, out var supportName))
            {
                Finish(false, $"No walkable land beneath saved Gulch pad at {pad.transform.position:F2}.");
                yield break;
            }

            Physics.SyncTransforms();
            yield return Settle(6);
            if (!motor.IsGrounded || !motor.WalkableSupportUnderCapsuleForDiagnostics)
            {
                Finish(false, $"Gulch pad staging did not settle on support: grounded={motor.IsGrounded}, "
                    + $"walkable={motor.WalkableSupportUnderCapsuleForDiagnostics}, position={motor.transform.position:F2}, support={supportName}.");
                yield break;
            }

            // The isolated test event exercises the real BoingPadUnlocker and
            // Rattle invention gate without touching a player's save.
            yield return null;
            GameEvents.RaiseBuildCompleted(TestInventionId);
            yield return null;
            if (!pad.gameObject.activeInHierarchy || !pad.CanInteract)
            {
                Finish(false, $"Craft unlock did not enable an interactable Gulch pad: active={pad.gameObject.activeInHierarchy}, "
                    + $"canInteract={pad.CanInteract}, position={pad.transform.position:F2}.");
                yield break;
            }

            var exposureWait = 0f;
            while (exposureWait < ExposureWaitLimit && !relay.IsExposed && !boss.IsDefeatedForDiagnostics)
            {
                exposureWait += Time.unscaledDeltaTime;
                yield return null;
            }

            if (!relay.IsExposed)
            {
                Finish(false, $"Rattle did not expose the relay within {exposureWait:F2}s at Gulch pad; "
                    + $"phase={boss.CurrentPhaseForVisuals}, hits={boss.CurrentHitsForVisuals}, Splat={motor.transform.position:F2}.");
                yield break;
            }

            var initialHits = boss.CurrentHitsForVisuals;
            var startPosition = motor.transform.position;
            var startTime = Time.unscaledTime;
            var peakY = startPosition.y;
            var peakPosition = startPosition;
            var hitPosition = startPosition;
            var hitTime = -1f;
            var closestRelayGap = float.PositiveInfinity;
            var closestRelayAt = 0f;
            var closestPlayerPosition = startPosition;
            var closestRelayPosition = relay.transform.position;
            var closestPlayerBounds = controller.bounds;
            var closestRelayBounds = relay.GetComponent<Collider>() != null
                ? relay.GetComponent<Collider>().bounds
                : new Bounds(relay.transform.position, Vector3.zero);
            var closestBoundsOverlap = false;
            var closestVerticalVelocity = motor.VerticalVelocity;
            var descentCrossedRelay = false;
            var launched = false;

            // Use the saved pad's actual public interaction path. This is the
            // launch a player receives after crafting and pressing Interact.
            pad.Interact(motor.gameObject);
            launched = motor.VerticalVelocity > 0.1f && !motor.IsGrounded;
            if (!launched)
            {
                Finish(false, $"Real pad Interact did not launch grounded Splat: padCanInteract={pad.CanInteract}, "
                    + $"grounded={motor.IsGrounded}, velocity={motor.VerticalVelocity:F2}, position={motor.transform.position:F2}.");
                yield break;
            }

            var elapsed = 0f;
            while (elapsed < FlightWaitLimit
                   && (boss.CurrentHitsForVisuals == initialHits || !motor.IsGrounded
                       || !motor.WalkableSupportUnderCapsuleForDiagnostics))
            {
                elapsed = Time.unscaledTime - startTime;
                if (motor.transform.position.y > peakY)
                {
                    peakY = motor.transform.position.y;
                    peakPosition = motor.transform.position;
                }
                if (hitTime < 0f && boss.CurrentHitsForVisuals > initialHits)
                {
                    hitTime = elapsed;
                    hitPosition = motor.transform.position;
                }
                var gap = HorizontalDistance(motor.transform.position, relay.transform.position);
                if (gap < closestRelayGap)
                {
                    closestRelayGap = gap;
                    closestRelayAt = elapsed;
                    closestPlayerPosition = motor.transform.position;
                    closestRelayPosition = relay.transform.position;
                    closestPlayerBounds = controller.bounds;
                    var relayCollider = relay.GetComponent<Collider>();
                    closestRelayBounds = relayCollider != null
                        ? relayCollider.bounds
                        : new Bounds(relay.transform.position, Vector3.zero);
                    closestBoundsOverlap = closestPlayerBounds.Intersects(closestRelayBounds);
                    closestVerticalVelocity = motor.VerticalVelocity;
                }

                if (relay.IsExposed && !motor.IsGrounded && motor.VerticalVelocity < -0.1f
                    && motor.transform.position.y > relay.transform.position.y - 0.1f
                    && gap <= RelayNearRadius)
                {
                    descentCrossedRelay = true;
                }

                // Once a hit has been accepted, wait for the bounce to land.
                if (boss.CurrentHitsForVisuals > initialHits && motor.IsGrounded
                    && motor.WalkableSupportUnderCapsuleForDiagnostics)
                {
                    break;
                }
                yield return null;
            }

            var hitCount = boss.CurrentHitsForVisuals;
            var hitDelta = hitCount - initialHits;
            var recoveryWait = 0f;
            while (hitDelta > 0 && recoveryWait < LandingWaitLimit
                   && (!motor.IsGrounded || !motor.WalkableSupportUnderCapsuleForDiagnostics))
            {
                recoveryWait += Time.unscaledDeltaTime;
                peakY = Mathf.Max(peakY, motor.transform.position.y);
                yield return null;
            }

            var finalPosition = motor.transform.position;
            var grounded = motor.IsGrounded;
            var walkable = motor.WalkableSupportUnderCapsuleForDiagnostics;
            var summary = $"Gulch Boing-to-Rattle relay: pad={pad.transform.position:F2}, support={supportName}, "
                + $"launch={startPosition:F2}, peak={peakPosition:F2}, hit={hitPosition:F2}@{hitTime:F2}s, "
                + $"hitCount={initialHits}->{hitCount}, peakY={peakY:F2}, "
                + $"closestRelayGap={closestRelayGap:F2}m@{closestRelayAt:F2}s, descentCrossedRelay={descentCrossedRelay}, "
                + $"closestPlayer={closestPlayerPosition:F2}/vy={closestVerticalVelocity:F2}, relay={closestRelayPosition:F2}, "
                + $"boundsOverlap={closestBoundsOverlap}, playerBounds={closestPlayerBounds}, relayBounds={closestRelayBounds}, "
                + $"exposureWait={exposureWait:F2}s, flightWait={elapsed:F2}s, landingWait={recoveryWait:F2}s, "
                + $"lastRattleCue='{_cueMessage}', lastRattlePriority={_cuePriority}, "
                + $"expectedCuePriority={_expectedCuePriority}, expectedCueDuration={_expectedCueDuration:F2}s, "
                + $"cueDuringExposure={_expectedCueDuringExposure}, exactCue={_expectedCueSeen}, "
                + $"boingUseEvent={_sawBoingUseEvent}, relayOpenAtEnd={relay.IsExposed}, "
                + $"groundedWalkable={grounded}/{walkable}, final={finalPosition:F2}.";
            var passed = launched && _sawBoingUseEvent && hitDelta == 1 && descentCrossedRelay
                && _expectedCueSeen && _expectedCueDuringExposure && _expectedCuePriority >= 110
                && grounded && walkable;
            Finish(passed, summary);
        }

        private BoingOMatic FindGulchPad()
        {
            var pads = FindObjectsByType<BoingOMatic>(FindObjectsInactive.Include);
            for (var i = 0; i < pads.Length; i++)
            {
                if (pads[i] != null && pads[i].name == GulchPadName)
                    return pads[i];
            }
            return null;
        }

        private static bool TryStageSupported(SplatMotor motor, CharacterController controller,
            Vector3 requestedPosition, out string supportName)
        {
            supportName = string.Empty;
            var rootToFeet = motor.transform.position.y - controller.bounds.min.y;
            var rayOrigin = new Vector3(requestedPosition.x, requestedPosition.y + 12f, requestedPosition.z);
            if (!Physics.Raycast(rayOrigin, Vector3.down, out var hit, 30f, motor.GroundSupportMask,
                    QueryTriggerInteraction.Ignore) || Vector3.Dot(hit.normal, Vector3.up) < 0.65f)
            {
                return false;
            }

            var wasEnabled = controller.enabled;
            controller.enabled = false;
            motor.transform.position = new Vector3(requestedPosition.x, hit.point.y + rootToFeet, requestedPosition.z);
            controller.enabled = wasEnabled;
            motor.HardResetState();
            supportName = hit.collider.name;
            return wasEnabled;
        }

        private static IEnumerator Settle(int frames)
        {
            for (var i = 0; i < frames; i++)
            {
                yield return new WaitForFixedUpdate();
                yield return null;
            }
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        private void OnThreatCue(CombatThreatCue cue)
        {
            if (cue.Source != CombatThreatSource.Rattle)
                return;

            _cueMessage = cue.Message;
            _cuePriority = cue.Priority;
            _cueDuration = cue.Duration;
            if (cue.Message == ExpectedCue && cue.Duration > 0f)
            {
                _expectedCueSeen = true;
                _expectedCuePriority = cue.Priority;
                _expectedCueDuration = cue.Duration;
            }
            var relay = FindAnyObjectByType<BossWeakPoint>();
            _expectedCueDuringExposure |= cue.Message == ExpectedCue && cue.Duration > 0f
                && relay != null && relay.IsExposed;
        }

        private void OnInventionUsed(string inventionId)
        {
            // The public Boing.Interact path raises this event synchronously.
            // It is intentionally recorded in the one final result row.
            if (inventionId == TestInventionId)
                _sawBoingUseEvent = true;
        }

        private bool _sawBoingUseEvent;

        private void Finish(bool pass, string summary)
        {
            if (_finished) return;
            _finished = true;
            StopListening();
            var label = pass ? "PASS" : "FAIL";
            Debug.Log($"[ArrivalGulchBoingRelayProbe] {label}: {summary} sawBoingUse={_sawBoingUseEvent}.");
            ArrivalPlayModeSmokeBridge.NotifyFinished(pass, summary);
            Destroy(this);
        }

        private void OnDestroy() => StopListening();

        private void StopListening()
        {
            if (!_listening) return;
            GameEvents.CombatThreatCueRequested -= OnThreatCue;
            GameEvents.InventionUsed -= OnInventionUsed;
            _listening = false;
        }
    }
}
#endif
