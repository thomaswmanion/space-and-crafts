#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.DebugTools
{
    /// <summary>
    /// Focused isolated regression for the smoke driver's safe Rattle approach radius.
    /// Only setup stages Splat near the authored waypoint; movement uses the production keyboard actions.
    /// </summary>
    public sealed class ArrivalSafeApproachProbe : MonoBehaviour
    {
        private const float ArrivalRadius = 1f;
        private const float Timeout = 5f;
        private Keyboard _keyboard;

        private IEnumerator Start()
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                Finish(false, "Refused: isolated fresh-save harness is not active.");
                yield break;
            }

            var motor = FindAnyObjectByType<SplatMotor>();
            var input = motor != null ? motor.GetComponent<SplatInputReader>() : null;
            var boss = FindAnyObjectByType<ScrapStormSentinel>();
            var scene = SceneManager.GetActiveScene();
            var boing = Resources.FindObjectsOfTypeAll<BoingOMatic>()
                .FirstOrDefault(candidate => candidate != null
                    && candidate.gameObject.scene == scene
                    && candidate.gameObject.name == "TEMP_ART_GulchBoingOMatic");
            var collider = motor != null ? motor.GetComponent<CharacterController>() : null;
            var padCollider = boing != null ? boing.GetComponent<Collider>() : null;
            if (motor == null || input == null || boss == null || boing == null
                || collider == null || padCollider == null)
            {
                Finish(false, $"Required Arrival objects missing: motor={motor != null}, input={input != null}, boss={boss != null}, gulchPad={boing != null}, playerCollider={collider != null}, padCollider={padCollider != null}.");
                yield break;
            }

            // Keep combat from changing the independent approach test. This alters only
            // the test scene's boss component; no phase, hit, or defeat state is written.
            boss.enabled = false;
            var away = padCollider.bounds.center - boss.transform.position;
            away.y = 0f;
            away = away.sqrMagnitude > 0.001f ? away.normalized : Vector3.back;
            var slamRadiusField = typeof(ScrapStormSentinel).GetField("slamRadius",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var slamRadius = slamRadiusField != null ? (float)slamRadiusField.GetValue(boss) : 3.4f;
            var padDistance = Vector3.ProjectOnPlane(padCollider.bounds.center - boss.transform.position,
                Vector3.up).magnitude;
            var stagingOffset = Mathf.Max(1.8f, slamRadius + 1.25f - padDistance);
            var target = padCollider.bounds.center + away * stagingOffset;
            var startCandidate = target + away * 2.2f;
            if (!Physics.Raycast(startCandidate + Vector3.up * 12f, Vector3.down,
                    out var startGround, 24f, motor.GroundSupportMask, QueryTriggerInteraction.Ignore))
            {
                Finish(false, $"No walkable support at isolated safe-approach staging point {startCandidate:F2}; target={target:F2}.");
                yield break;
            }

            motor.transform.position = startGround.point + Vector3.up * 0.05f;
            motor.HardResetState();
            Physics.SyncTransforms();
            for (var frame = 0; frame < 6; frame++)
            {
                yield return new WaitForFixedUpdate();
                yield return null;
            }

            _keyboard = InputSystem.AddDevice<Keyboard>();
            if (_keyboard == null)
            {
                Finish(false, "Could not add an isolated keyboard for production action-map input.");
                yield break;
            }

            var start = motor.transform.position;
            var elapsed = 0f;
            while (elapsed < Timeout && motor.transform.position.y > -2f)
            {
                var distance = Vector3.Distance(motor.transform.position, target);
                var withinArrival = motor.IsGrounded && distance <= ArrivalRadius;
                InputSystem.QueueStateEvent(_keyboard, withinArrival
                    ? new KeyboardState() : KeyboardToward(target));
                if (withinArrival && motor.PlanarVelocity.magnitude <= 0.25f)
                {
                    elapsed += Time.deltaTime;
                    yield return null;
                    break;
                }
                elapsed += Time.deltaTime;
                yield return null;
            }

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            var finalOffset = motor.transform.position - target;
            var planarDistance = new Vector2(finalOffset.x, finalOffset.z).magnitude;
            var fullDistance = finalOffset.magnitude;
            var supportName = Physics.Raycast(collider.bounds.center, Vector3.down,
                out var supportHit, collider.bounds.extents.y + 0.4f, motor.GroundSupportMask,
                QueryTriggerInteraction.Ignore) && supportHit.collider != null
                ? supportHit.collider.name : "none";
            var reached = motor.IsGrounded && fullDistance <= ArrivalRadius
                && motor.PlanarVelocity.magnitude <= 0.25f && input.Move.sqrMagnitude <= 0.01f
                && supportName != "none";
            var summary = $"Safe-approach regression: start={start:F2}, target={target:F2}, final={motor.transform.position:F2}, planar={planarDistance:F2}m, vertical={finalOffset.y:F2}m, full={fullDistance:F2}m/{ArrivalRadius:F2}m, grounded={motor.IsGrounded}, support={supportName}, productionMove={input.Move:F2}, velocity={motor.PlanarVelocity:F2}, elapsed={elapsed:F2}s, startSupport={startGround.collider.name}.";
            Debug.Log($"[ArrivalSafeApproachProbe] {(reached ? "PASS" : "FAIL")}: {summary}");
            Finish(reached, summary);
        }

        private static KeyboardState KeyboardToward(Vector3 target)
        {
            var desired = target - FindAnyObjectByType<SplatMotor>().transform.position;
            desired.y = 0f;
            var cameraTransform = Camera.main != null ? Camera.main.transform : null;
            var forward = cameraTransform != null ? cameraTransform.forward : Vector3.forward;
            var right = cameraTransform != null ? cameraTransform.right : Vector3.right;
            forward.y = 0f;
            right.y = 0f;
            forward.Normalize();
            right.Normalize();
            var move = desired.sqrMagnitude > 0.001f
                ? new Vector2(Vector3.Dot(desired.normalized, right),
                    Vector3.Dot(desired.normalized, forward))
                : Vector2.zero;
            var keys = new System.Collections.Generic.List<Key>(2);
            if (move.y >= 0.35f) keys.Add(Key.W);
            else if (move.y <= -0.35f) keys.Add(Key.S);
            if (move.x >= 0.35f) keys.Add(Key.D);
            else if (move.x <= -0.35f) keys.Add(Key.A);
            return new KeyboardState(keys.ToArray());
        }

        private void Finish(bool passed, string report)
        {
            if (_keyboard != null && _keyboard.added)
                InputSystem.RemoveDevice(_keyboard);
            ArrivalPlayModeSmokeBridge.NotifyFinished(passed, report);
        }
    }
}
#endif
