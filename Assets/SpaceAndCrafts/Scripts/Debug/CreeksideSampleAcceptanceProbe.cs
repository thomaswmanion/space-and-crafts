#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class CreeksideSampleAcceptanceProbe
    {
        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera, Action<bool, string> done)
        {
            var site = UnityEngine.Object.FindAnyObjectByType<RainbowPortableCrossing>();
            var kit = UnityEngine.Object.FindAnyObjectByType<RainbowPortableCraftKit>();
            var controller = motor != null ? motor.GetComponent<CharacterController>() : null;
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || site == null || site.IsComplete
                || kit == null || motor == null || input == null || camera == null || controller == null)
            { done(false, "Fresh isolated crossing, kit and player required."); yield break; }
            var position = motor.transform.position;
            var rotation = motor.transform.rotation;
            var span = kit.StagePlacementForAcceptance("rainbow_spring_span", site.Center, 0f);
            try
            {
                if (span == null) { done(false, "Could not stage span."); yield break; }
                if (site.CollectSample()) { done(false, "Sample accepted before crossing."); yield break; }
                controller.enabled = false;
                motor.transform.position = site.Entry + Vector3.up * .2f;
                controller.enabled = true;
                motor.HardResetState();
                Physics.SyncTransforms();
                float deadline = Time.time + 20f;
                while (!site.IsComplete && Time.time < deadline)
                {
                    var delta = Vector3.ProjectOnPlane(site.Exit - motor.transform.position, Vector3.up);
                    var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                    var dir = delta.normalized;
                    input.DebugSetMove(new Vector2(Vector3.Dot(dir, Vector3.Cross(Vector3.up, forward)), Vector3.Dot(dir, forward)));
                    yield return null;
                }
                input.DebugClear();
                if (!site.IsComplete || !site.SampleAvailable)
                { done(false, "Span traversal did not unlock sample."); yield break; }
                deadline = Time.time + 12f;
                while (Time.time < deadline)
                {
                    var delta = site.SampleTarget - motor.transform.position;
                    if (motor.IsGrounded && delta.magnitude < 2f) break;
                    var dir = Vector3.ProjectOnPlane(delta, Vector3.up).normalized;
                    var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                    input.DebugSetMove(new Vector2(Vector3.Dot(dir, Vector3.Cross(Vector3.up, forward)), Vector3.Dot(dir, forward)));
                    yield return null;
                }
                input.DebugClear();
                yield return null;
                if (!site.CollectSample() || !site.SampleCollected || site.CollectSample())
                { done(false, $"Sample failed: available={site.SampleAvailable}, grounded={motor.IsGrounded}, distance={Vector3.Distance(motor.transform.position, site.SampleTarget):F2}, player={motor.transform.position}, target={site.SampleTarget}."); yield break; }
                var saved = PlayerProgressSave.Load();
                if (saved.claimedWonderIds == null || !saved.claimedWonderIds.Contains(RainbowPortableCrossing.SampleRewardId))
                { done(false, "Sample reward missing from disk."); yield break; }
                done(true, "Staged span, motor traversal, sample collection, duplicate rejection and disk reward passed. Scene reload not exercised.");
            }
            finally
            {
                input.DebugClear();
                kit.ClearStagedPlacementForAcceptance(span);
                controller.enabled = false;
                motor.transform.SetPositionAndRotation(position, rotation);
                controller.enabled = true;
                motor.HardResetState();
                Physics.SyncTransforms();
            }
        }
    }
}
#endif
