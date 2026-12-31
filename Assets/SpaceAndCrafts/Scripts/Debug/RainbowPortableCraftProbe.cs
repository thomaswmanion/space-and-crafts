#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowPortableCraftProbe
    {
        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera, Action<bool,string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || motor == null || input == null || camera == null)
            { done(false, "Isolated player required."); yield break; }
            var kit = UnityEngine.Object.FindAnyObjectByType<RainbowPortableCraftKit>();
            var controller = motor.GetComponent<CharacterController>();
            var session = UnityEngine.Object.FindAnyObjectByType<LevelSession>();
            const string id = RainbowFieldPairInventions.SlingId;
            if (kit == null || controller == null || session == null || session.HasInvention(id))
            { done(false, "Fresh kit and locked sling required."); yield break; }
            try
            {
                bool locked = !kit.BeginPlacement(id);
                if (!locked) { done(false, "Locked placement accepted."); yield break; }
                GameEvents.RaiseBuildCompleted(id);
                controller.enabled = false; motor.transform.position = Vector3.up * 10000f; controller.enabled = true;
                motor.HardResetState(); Physics.SyncTransforms();
                if (!kit.BeginPlacement(id)) { done(false, "Unlocked placement rejected."); yield break; }
                // Check before the respawn safety net returns the player from the sky.
                bool unsafeRejected = !kit.PreviewValid && !kit.ConfirmPlacement();
                kit.CancelPlacement();
                if (!unsafeRejected) { done(false, "Unsupported ground accepted."); yield break; }
                var p = RainbowMaterialWorkshop.Ground(-490f, 65f);
                if (Physics.Raycast(p + Vector3.up * 15f, Vector3.down, out var hit, 40f,
                    SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)) p.y = hit.point.y + .1f;
                controller.enabled = false; motor.transform.position = p; controller.enabled = true;
                motor.HardResetState(); Physics.SyncTransforms();
                if (!kit.BeginPlacement(id)) { done(false, "Unlocked placement rejected."); yield break; }
                yield return null; yield return null;
                if (!kit.PreviewValid) { done(false, "Staged ground preview invalid."); yield break; }
                float initialYaw = kit.PreviewYaw;
                var keyboard = InputSystem.AddDevice<Keyboard>();
                bool rotationPassed = false;
                try
                {
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.X));
                    yield return null; yield return null;
                    float turnedYaw = kit.PreviewYaw;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    yield return null; yield return null;
                    camera = Camera.main;
                    if (camera == null) { done(false, "Gameplay camera unavailable during placement test."); yield break; }
                    var previousRotation = camera.transform.rotation;
                    camera.transform.rotation = Quaternion.Euler(0, 90, 0) * previousRotation;
                    // Evaluate the preview with the camera actually rotated before
                    // the camera rig's next LateUpdate can restore its pose.
                    kit.SendMessage("UpdatePreview");
                    rotationPassed = Mathf.Abs(Mathf.DeltaAngle(initialYaw, turnedYaw) - 15f) < .1f
                        && Mathf.Abs(Mathf.DeltaAngle(turnedYaw, kit.PreviewYaw)) < .1f;
                    camera.transform.rotation = previousRotation;
                    kit.SendMessage("UpdatePreview");
                }
                finally { InputSystem.RemoveDevice(keyboard); }
                if (!rotationPassed) { done(false, "Placement rotation or camera independence failed."); yield break; }
                // Exercise the real scroll control at both limits, then restore the
                // default so the launch check uses its original staging position.
                var mouse = InputSystem.AddDevice<Mouse>();
                bool distancePassed = false;
                try
                {
                    float Distance() => Vector3.ProjectOnPlane(
                        kit.PreviewPosition - motor.transform.position, Vector3.up).magnitude;
                    float initialDistance = Distance();
                    for (int i = 0; i < 7; i++)
                    {
                        InputSystem.QueueStateEvent(mouse, new MouseState { scroll = new Vector2(0, 120) });
                        yield return null; yield return null;
                    }
                    float far = Distance();
                    for (int i = 0; i < 8; i++)
                    {
                        InputSystem.QueueStateEvent(mouse, new MouseState { scroll = new Vector2(0, -120) });
                        yield return null; yield return null;
                    }
                    float near = Distance();
                    for (int i = 0; i < 2; i++)
                    {
                        InputSystem.QueueStateEvent(mouse, new MouseState { scroll = new Vector2(0, 120) });
                        yield return null; yield return null;
                    }
                    distancePassed = Mathf.Abs(initialDistance - 3.5f) < .15f
                        && Mathf.Abs(far - 7f) < .15f && Mathf.Abs(near - 2f) < .15f
                        && Mathf.Abs(Distance() - 3.5f) < .15f;
                }
                finally { InputSystem.RemoveDevice(mouse); }
                if (!distancePassed) { done(false, "Scroll placement distance or bounds failed."); yield break; }
                float expectedYaw = kit.PreviewYaw;
                int before = kit.PlacementCount;
                input.DebugPulseInteract();
                yield return null; yield return null;
                if (kit.IsPlacing || kit.PlacementCount != before + 1)
                { done(false, "Live confirm did not place craft."); yield break; }
                var loaded = PlayerProgressSave.Load();
                var savedRecord = loaded.portableCrafts.FindLast(record => record != null && record.id == id);
                bool saved = savedRecord != null && Mathf.Abs(Mathf.DeltaAngle(expectedYaw, savedRecord.yaw)) < .1f;
                Vector3 position = savedRecord != null ? savedRecord.position : Vector3.zero;
                CraftPinwheelBoost boost = null;
                foreach (var candidate in UnityEngine.Object.FindObjectsByType<CraftPinwheelBoost>())
                    if (candidate.InventionId == id && Vector3.Distance(candidate.transform.position, position) < .1f) boost = candidate;
                if (!saved || boost == null) { done(false, "Placed craft or disk record missing."); yield break; }
                bool launched = false;
                Action<SplatMotor> handler = m => { if (m == motor) launched = true; };
                boost.Boosted += handler;
                try
                {
                    var approach = position - Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized * 3f;
                    controller.enabled = false; motor.transform.position = approach + Vector3.up * .1f; controller.enabled = true;
                    motor.HardResetState(); Physics.SyncTransforms();
                    float deadline = Time.time + 6f;
                    while (!launched && Time.time < deadline)
                    {
                        var dir = position - motor.transform.position; dir.y = 0; dir.Normalize();
                        var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                        var right = Vector3.ProjectOnPlane(camera.transform.right, Vector3.up).normalized;
                        input.DebugSetMove(new Vector2(Vector3.Dot(dir, right), Vector3.Dot(dir, forward)));
                        yield return null;
                    }
                }
                finally { boost.Boosted -= handler; }
                var parent = kit.transform.parent;
                UnityEngine.Object.Destroy(kit.gameObject);
                yield return null;
                bool wasRestoring = PlayerProgressSave.ShouldRestoreSessionProgress;
                PlayerProgressSave.BeginContinueSession();
                var restoredKit = RainbowPortableCraftKit.Create(parent);
                yield return null; yield return null;
                bool restored = restoredKit != null && restoredKit.PlacementCount == before + 1;
                bool removed = restored && restoredKit.RemoveLastPlacement();
                bool diskRemoved = removed && PlayerProgressSave.Load().portableCrafts.Count == before;
                if (!wasRestoring) PlayerProgressSave.BeginFreshSession();
                done(launched && restored && removed && diskRemoved, $"Rotation, distance bounds and camera independence passed, locked rejected={locked}, unsafe rejected={unsafeRejected}, live placement and disk record={saved}, launch={launched}, fresh kit restored={restored}, removal saved={diskRemoved}. Full scene reload untested.");
            }
            finally
            {
                if (kit != null && kit.IsPlacing) kit.CancelPlacement();
                input.DebugClear();
            }
        }
    }
}
#endif
