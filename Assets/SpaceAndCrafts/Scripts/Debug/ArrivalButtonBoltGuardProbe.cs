#if UNITY_EDITOR
using System.Collections;
using System.Text;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.DebugTools
{
    /// <summary>
    /// Fresh-save behavior acceptance for the regular Button-Bolt Guard.
    /// The probe repositions Splat at runtime only; the scene is never saved.
    /// </summary>
    public sealed class ArrivalButtonBoltGuardProbe : MonoBehaviour
    {
        private const float PatrolObservationSeconds = 0.8f;
        private const float StateTimeoutSeconds = 4f;
        private const float PlayerApproachMeters = 3.2f;
        private readonly StringBuilder _report = new();

        private IEnumerator Start()
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive
                || !PersistentStoragePaths.IsWithinRoot(PlayerProgressSave.SavePath))
            {
                Finish(false, "Refused: an isolated fresh-save session is not active.");
                yield break;
            }

            if (SceneManager.GetActiveScene().name != "RainbowWorld_Arrival")
            {
                Finish(false, "Refused: the active scene is not RainbowWorld_Arrival.");
                yield break;
            }

            var guard = FindAnyObjectByType<ScrapButtonBoltGuard>();
            var motor = FindAnyObjectByType<SplatMotor>();
            var controller = motor != null ? motor.GetComponent<CharacterController>() : null;
            if (guard == null || motor == null || controller == null)
            {
                Finish(false, $"Required actor missing: guard={guard != null}, Splat={motor != null}, controller={controller != null}.");
                yield break;
            }

            DisableOtherCraftAI(guard);

            var initialGuardPosition = guard.transform.position;
            var initialPlayerPosition = motor.transform.position;
            var away = Vector3.ProjectOnPlane(initialPlayerPosition - initialGuardPosition, Vector3.up);
            if (away.sqrMagnitude < 0.01f) away = Vector3.back;
            away.Normalize();
            if (Vector3.Distance(initialPlayerPosition, initialGuardPosition) < 8f)
            {
                if (!TryGetSupportedPosition(guard.transform.position + away * 10f, motor.GroundSupportMask, out var farPosition))
                {
                    Finish(false, "Could not find walkable staging ground outside the guard's notice radius.");
                    yield break;
                }

                PlacePlayer(motor, controller, farPosition);
            }

            var patrolStart = guard.transform.position;
            yield return new WaitForSeconds(PatrolObservationSeconds);
            var patrolDisplacement = Vector3.ProjectOnPlane(guard.transform.position - patrolStart, Vector3.up).magnitude;
            if (patrolDisplacement < 0.08f || guard.IsWindingUpForDiagnostics || guard.IsChargingForDiagnostics)
            {
                Finish(false, $"Patrol check failed: displacement={patrolDisplacement:F2}m, telegraph={guard.IsWindingUpForDiagnostics}, charge={guard.IsChargingForDiagnostics}.");
                yield break;
            }
            Record($"Guard patrolled {patrolDisplacement:F2}m on supported land while Splat remained outside notice range.");

            if (!TryGetSupportedPosition(guard.transform.position + away * PlayerApproachMeters,
                    motor.GroundSupportMask, out var approachPosition))
            {
                Finish(false, "Could not find walkable approach ground for the guard's notice/tell check.");
                yield break;
            }
            PlacePlayer(motor, controller, approachPosition);

            var elapsed = 0f;
            while (elapsed < StateTimeoutSeconds && !guard.IsWindingUpForDiagnostics)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
            if (!guard.IsWindingUpForDiagnostics || guard.IsChargingForDiagnostics)
            {
                Finish(false, $"Guard did not enter a distinct telegraph from the supported approach in {elapsed:F2}s.");
                yield break;
            }
            Record("Guard entered its readable Telegraph state before charging.");

            var firstShotAccepted = guard.ReceiveWaterShot(
                guard.transform.position + Vector3.up * 0.6f, -away, 0.8f);
            if (!firstShotAccepted || !guard.IsWaterStaggeredForDiagnostics
                || guard.IsWindingUpForDiagnostics || guard.IsChargingForDiagnostics
                || !guard.IsWaterCounterRecoveringForDiagnostics
                || guard.WaterCounterRecoveryRemainingForDiagnostics < 1.1f)
            {
                Finish(false, $"Water hit did not interrupt the telegraph: accepted={firstShotAccepted}, staggered={guard.IsWaterStaggeredForDiagnostics}, telegraph={guard.IsWindingUpForDiagnostics}, charge={guard.IsChargingForDiagnostics}.");
                yield break;
            }
            Record("Water hit during Telegraph was accepted, staggered the Guard, and cancelled the shove.");

            yield return new WaitForSeconds(0.85f);
            if (!guard.IsWaterCounterRecoveringForDiagnostics || guard.IsChargingForDiagnostics
                || guard.WaterCounterRecoveryRemainingForDiagnostics <= 0f)
            {
                Finish(false, "Guard did not retain the safe counter window after the stagger.");
                yield break;
            }

            elapsed = 0f;
            while (elapsed < StateTimeoutSeconds && !guard.IsChargingForDiagnostics)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
            if (!guard.IsChargingForDiagnostics)
            {
                Finish(false, $"Guard did not recover and return to Charge after the first water stagger; waited {elapsed:F2}s.");
                yield break;
            }

            var secondShotAccepted = guard.ReceiveWaterShot(
                guard.transform.position + Vector3.up * 0.6f, -away, 0.8f);
            if (!secondShotAccepted || !guard.IsWaterStaggeredForDiagnostics
                || guard.IsWindingUpForDiagnostics || guard.IsChargingForDiagnostics)
            {
                Finish(false, $"Water hit did not interrupt Charge: accepted={secondShotAccepted}, staggered={guard.IsWaterStaggeredForDiagnostics}, telegraph={guard.IsWindingUpForDiagnostics}, charge={guard.IsChargingForDiagnostics}.");
                yield break;
            }
            Record("Water hit during Charge was accepted, staggered the Guard, and cancelled the shove.");

            elapsed = 0f;
            while (elapsed < StateTimeoutSeconds && (guard.IsWaterStaggeredForDiagnostics || guard.IsChargingForDiagnostics))
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
            if (guard.IsWaterStaggeredForDiagnostics || guard.IsChargingForDiagnostics)
            {
                Finish(false, "Guard did not leave its second stagger/charge before the stomp setup timeout.");
                yield break;
            }

            var guardCollider = guard.GetComponent<CapsuleCollider>();
            if (guardCollider == null || !TryGetSupportedPosition(guard.transform.position,
                    motor.GroundSupportMask, out var groundAtGuard))
            {
                Finish(false, "Could not stage the stomp above supported ground at the guard.");
                yield break;
            }

            var feetAboveGuard = guardCollider.bounds.max.y + 1.6f;
            PlacePlayer(motor, controller, new Vector3(groundAtGuard.x, feetAboveGuard, groundAtGuard.z));

            // Allow the production motor to begin a genuine gravity-driven fall;
            // the test does not set velocity or call any stomp helper.
            var airborneWait = 0f;
            while (airborneWait < 0.8f && (motor.IsGrounded || motor.VerticalVelocity >= -0.1f))
            {
                airborneWait += Time.deltaTime;
                yield return null;
            }
            if (motor.IsGrounded || motor.VerticalVelocity >= -0.1f || motor.AirborneStompSequenceId <= 0)
            {
                Finish(false, $"Splat did not enter a production falling/stomp arc above the Guard: grounded={motor.IsGrounded}, vy={motor.VerticalVelocity:F2}, arc={motor.AirborneStompSequenceId}.");
                yield break;
            }

            var stompWait = 0f;
            while (stompWait < 1.2f && !guard.IsDefeated)
            {
                stompWait += Time.deltaTime;
                yield return null;
            }
            if (!guard.IsDefeated || !motor.IsStompBounceProtected || motor.VerticalVelocity <= 0f)
            {
                Finish(false, $"Gravity-driven downward stomp did not defeat/bounce from the Guard: defeated={guard.IsDefeated}, bounceProtected={motor.IsStompBounceProtected}, vy={motor.VerticalVelocity:F2}, wait={stompWait:F2}s.");
                yield break;
            }

            Record("A real downward landing stomp defeated the Guard and produced Splat's protected upward bounce.");
            Finish(true, _report.ToString());
        }

        private static void DisableOtherCraftAI(ScrapButtonBoltGuard guard)
        {
            var behaviours = FindObjectsByType<MonoBehaviour>();
            foreach (var behaviour in behaviours)
            {
                if (behaviour != null && behaviour != guard
                    && behaviour.isActiveAndEnabled && behaviour is IWaterReactiveCraft)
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

        private static void PlacePlayer(SplatMotor motor, CharacterController controller, Vector3 position)
        {
            controller.enabled = false;
            motor.transform.position = position;
            motor.HardResetState();
            controller.enabled = true;
            Physics.SyncTransforms();
        }

        private void Record(string line)
        {
            _report.AppendLine("PASS: " + line);
            Debug.Log("[ArrivalSmoke][ButtonBolt] " + line);
        }

        private void Finish(bool pass, string summary)
        {
            var report = summary;
            if (pass) report = "Button-Bolt Guard isolated acceptance passed.\n" + report;
            Debug.Log((pass ? "[ArrivalSmoke][ButtonBolt] PASSED\n" : "[ArrivalSmoke][ButtonBolt] FAILED\n") + report);
            ArrivalPlayModeSmokeBridge.NotifyFinished(pass, report);
            Destroy(gameObject);
        }
    }
}
#endif
