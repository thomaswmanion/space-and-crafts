#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowPortableCrossingProbe
    {
        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera, Action<bool,string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || motor == null || input == null || camera == null)
            { done(false, "Isolated player required."); yield break; }
            var site = UnityEngine.Object.FindAnyObjectByType<RainbowPortableCrossing>();
            var kit = UnityEngine.Object.FindAnyObjectByType<RainbowPortableCraftKit>();
            var session = UnityEngine.Object.FindAnyObjectByType<LevelSession>();
            var controller = motor.GetComponent<CharacterController>();
            if (site == null || kit == null || session == null || controller == null || site.IsComplete)
            { done(false, "Fresh crossing and kit required."); yield break; }
            try
            {
                GameEvents.RaiseBuildCompleted(RainbowPortableCrossingSiteBlueprint);
                // Align the camera with the banks using the same look input as play.
                float deadline = Time.time + 15f;
                while (Time.time < deadline)
                {
                    var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                    float angle = Vector3.SignedAngle(forward, Vector3.forward, Vector3.up);
                    if (Mathf.Abs(angle) < 1f) break;
                    input.DebugSetLook(new Vector2(Mathf.Clamp(angle / 25f,-1f,1f), 0));
                    yield return null;
                }
                input.DebugSetLook(Vector2.zero);
                var dir = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                if (Vector3.Angle(dir, Vector3.forward) > 2f)
                { done(false, "Camera could not align to crossing."); yield break; }
                var p = site.Center - dir * 3.5f;
                if (Physics.Raycast(p + Vector3.up * 10f, Vector3.down, out var hit, 25f,
                    SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)) p.y = hit.point.y + .1f;
                controller.enabled = false; motor.transform.position = p; controller.enabled = true;
                motor.HardResetState(); Physics.SyncTransforms();
                yield return null;
                if (!kit.BeginPlacement(RainbowPortableSpanSites.Blueprint))
                { done(false, "Span placement rejected."); yield break; }
                yield return null;
                if (!kit.PreviewValid || Vector3.Distance(kit.PreviewPosition, site.Center) > 1.5f)
                { done(false, $"Crossing preview valid={kit.PreviewValid}, distance={Vector3.Distance(kit.PreviewPosition, site.Center):F2}." ); yield break; }
                input.DebugPulseInteract();
                yield return null; yield return null;
                if (kit.IsPlacing) { done(false, "Span confirmation failed."); yield break; }
                deadline = Time.time + 12f;
                bool onDeck = false;
                while (!site.IsComplete && Time.time < deadline)
                {
                    var feet = motor.transform.position;
                    feet.y = controller.bounds.min.y;
                    if (Physics.Raycast(feet + Vector3.up * .2f, Vector3.down, out var support, .8f,
                        ~0, QueryTriggerInteraction.Ignore))
                    {
                        var bridge = support.transform.GetComponentInParent<SpaceAndCrafts.Crafting.CraftBridgeContraption>();
                        if (bridge != null && kit.OwnsPlacement(bridge.transform) && motor.IsGrounded) onDeck = true;
                    }
                    var target = site.Exit + Vector3.forward;
                    var direction = target - motor.transform.position; direction.y = 0; direction.Normalize();
                    var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                    var right = Vector3.ProjectOnPlane(camera.transform.right, Vector3.up).normalized;
                    input.DebugSetMove(new Vector2(Vector3.Dot(direction, right), Vector3.Dot(direction, forward)));
                    yield return null;
                }
                var saved = PlayerProgressSave.Load();
                bool claim = saved.claimedWonderIds != null && saved.claimedWonderIds.Contains(RainbowPortableCrossing.RewardId);
                done(onDeck && site.IsComplete && claim,
                    $"Portable span deck={onDeck}, crossing={site.IsComplete}, disk claim={claim}. Approach and unlock staged; full scene reload untested.");
            }
            finally { if (kit != null && kit.IsPlacing) kit.CancelPlacement(); input.DebugClear(); }
        }
        private const string RainbowPortableCrossingSiteBlueprint = RainbowPortableSpanSites.Blueprint;
    }
}
#endif
