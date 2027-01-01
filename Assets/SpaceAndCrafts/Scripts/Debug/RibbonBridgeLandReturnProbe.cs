#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RibbonBridgeLandReturnProbe
    {
        // Supply world-space points on the return centerline, from the missed landing to the bank.
        public static IEnumerator Run(GameObject landReturn, Vector3 start, Vector3 bank,
            SplatMotor motor, SplatInputReader input, Camera camera, Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || landReturn == null
                || !landReturn.activeInHierarchy || motor == null || input == null || camera == null)
            { done(false, "An active return and isolated player session are required."); yield break; }

            var controller = motor.GetComponent<CharacterController>();
            var colliders = landReturn.GetComponentsInChildren<Collider>();
            if (controller == null || colliders.Length == 0)
            { done(false, "Return collider or player controller missing."); yield break; }

            bool Support(Vector3 point, out RaycastHit best)
            {
                best = default;
                bool found = false;
                var ray = new Ray(point + Vector3.up * 6f, Vector3.down);
                foreach (var c in colliders)
                {
                    if (c == null || !c.enabled || c.isTrigger
                        || !c.Raycast(ray, out var hit, 12f) || hit.normal.y < .65f) continue;
                    if (!found || hit.point.y > best.point.y) { best = hit; found = true; }
                }
                return found;
            }

            int samples = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(start, bank) / .35f));
            Vector3 previous = Vector3.zero, first = Vector3.zero, last = Vector3.zero;
            for (int i = 0; i <= samples; i++)
            {
                if (!Support(Vector3.Lerp(start, bank, i / (float)samples), out var hit))
                { done(false, $"Return support missing at sample {i}/{samples}."); yield break; }
                if (i > 0 && Mathf.Abs(hit.point.y - previous.y) > .4f)
                { done(false, $"Return height discontinuity at sample {i}."); yield break; }
                if (i == 0) first = hit.point;
                previous = last = hit.point;
            }

            int oldRate = Time.captureFramerate;
            Time.captureFramerate = 30;
            try
            {
                controller.enabled = false;
                motor.transform.position = first + Vector3.up * 1.5f;
                controller.enabled = true;
                motor.HardResetState();
                Physics.SyncTransforms();
                yield return null;
                // Release above the shoulder and let the production motor fall under gravity.
                bool descending = false, airborne = false;
                float settleUntil = Time.time + 3f;
                while (Time.time < settleUntil)
                {
                    airborne |= !motor.IsGrounded;
                    descending |= !motor.IsGrounded && motor.VerticalVelocity < -0.5f;
                    if (airborne && motor.IsGrounded) break;
                    yield return null;
                }
                if (!descending || !motor.IsGrounded || !motor.WalkableSupportUnderCapsuleForDiagnostics
                    || Mathf.Abs(motor.transform.position.y - first.y) > 1f)
                { done(false, "Airborne drop did not land on supported shoulder."); yield break; }
                // Wait for the controller's contact and support probes to agree
                // before measuring the walking segment after the gravity drop.
                int stableFrames = 0;
                float stableUntil = Time.time + 2f;
                while (stableFrames < 3 && Time.time < stableUntil)
                {
                    stableFrames = motor.IsGrounded && motor.WalkableSupportUnderCapsuleForDiagnostics
                        ? stableFrames + 1 : 0;
                    yield return null;
                }
                if (stableFrames < 3) { done(false, "Landing did not settle on the shoulder."); yield break; }
                int movingSamples = 0, groundedSamples = 0;
                string firstUnsupported = "";
                float deadline = Time.time + 12f;
                while (Time.time < deadline)
                {
                    var p = motor.transform.position;
                    movingSamples++;
                    if (motor.IsGrounded && motor.WalkableSupportUnderCapsuleForDiagnostics) groundedSamples++;
                    else if (firstUnsupported.Length == 0) firstUnsupported = $" position={p:F2}, grounded={motor.IsGrounded}, support={motor.WalkableSupportUnderCapsuleForDiagnostics}.";
                    var delta = Vector3.ProjectOnPlane(last - p, Vector3.up);
                    if (delta.magnitude < .65f && motor.IsGrounded)
                    {
                        bool supported = movingSamples >= 3 && groundedSamples >= movingSamples * .90f;
                        done(supported, $"Airborne drop landed; return has {samples + 1} support samples; motor reached bank with {groundedSamples}/{movingSamples} grounded frames.{firstUnsupported}"); yield break;
                    }
                    if (p.y < Mathf.Min(first.y, last.y) - 2f) break;
                    var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                    var dir = delta.normalized;
                    input.DebugSetMove(new Vector2(Vector3.Dot(dir, Vector3.Cross(Vector3.up, forward)),
                        Vector3.Dot(dir, forward)));
                    yield return null;
                }
                done(false, $"Return traversal stalled at {motor.transform.position:F2}, bank={last:F2}.");
            }
            finally { input.DebugClear(); Time.captureFramerate = oldRate; }
        }
    }
}
#endif
