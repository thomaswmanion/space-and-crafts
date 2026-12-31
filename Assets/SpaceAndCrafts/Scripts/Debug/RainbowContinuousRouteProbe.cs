#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    /// <summary>Walks between regional stations using the live motor without repositioning it.</summary>
    public static class RainbowContinuousRouteProbe
    {
        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera,
            Action<bool, string> done)
        {
            var quests = UnityEngine.Object.FindAnyObjectByType<RainbowExpanseQuests>();
            if (motor == null || input == null || camera == null || quests == null)
            {
                done(false, "Missing player, camera or regional quests.");
                yield break;
            }
            int previousRate = Time.captureFramerate;
            Time.captureFramerate = 30;
            float travelled = 0f;
            var previous = motor.transform.position;
            try
            {
                var session = UnityEngine.Object.FindAnyObjectByType<LevelSession>();
                if (session == null) { done(false, "Missing level session."); yield break; }
                if (!session.HasInvention("craft_pinwheel_boost"))
                {
                    yield return BuildFieldCraft(motor, input, camera, session, "material_rainbow_goo", "craft_pinwheel_boost");
                    if (!session.HasInvention("craft_pinwheel_boost"))
                    { done(false, "Could not collect Rainbow Goo and build Paper Pinwheel via interaction."); yield break; }
                }
                if (!session.HasInvention("craft_ribbon_bridge"))
                {
                    yield return BuildFieldCraft(motor, input, camera, session, "component_spring", "craft_ribbon_bridge");
                    if (!session.HasInvention("craft_ribbon_bridge"))
                    { done(false, "Could not collect the spring and build the Ribbon Bridge via interaction."); yield break; }
                }
                previous = motor.transform.position;
                // Visit the first station of each region in sequence. No transforms are assigned.
                for (int route = 0; route < quests.RouteCount; route++)
                {
                    var station = quests.RouteStation(route, 0);
                    if (station == null)
                    {
                        done(false, $"Missing station {route}.");
                        yield break;
                    }
                    Vector3 target = station.transform.position;
                    float deadline = Time.time + 150f;
                    float lastProgress = Time.time;
                    Vector3 progressPosition = motor.transform.position;
                    float minDistance = float.PositiveInfinity;
                    Vector3 lastSteer = target;
                    while (Time.time < deadline)
                    {
                        var position = motor.transform.position;
                        travelled += Vector3.Distance(position, previous);
                        previous = position;
                        Vector3 delta = Vector3.ProjectOnPlane(target - position, Vector3.up);
                        float distance = delta.magnitude;
                        minDistance = Mathf.Min(minDistance, distance);
                        if (distance <= 2f) break;
                        if (Vector3.ProjectOnPlane(position - progressPosition, Vector3.up).magnitude > .5f)
                        {
                            progressPosition = position;
                            lastProgress = Time.time;
                        }
                        if (Time.time - lastProgress > 8f)
                        {
                            done(false, $"Blocked region {route}: pos={position:F1} target={target:F1} remaining={distance:F1}m min={minDistance:F1}m walked={travelled:F1}m.");
                            yield break;
                        }
                        var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                        var right = Vector3.Cross(Vector3.up, forward);
                        Vector3 steer = target;
                        if (RainbowTrailNavigator.TryGetSteeringPoint(position, target, out var trailPoint))
                            steer = trailPoint;
                        lastSteer = steer;
                        var direction = Vector3.ProjectOnPlane(steer - position, Vector3.up).normalized;
                        input.DebugSetMove(new Vector2(Vector3.Dot(direction, right), Vector3.Dot(direction, forward)));
                        yield return null;
                    }
                    input.DebugSetMove(Vector2.zero);
                    if (Vector3.ProjectOnPlane(target - motor.transform.position, Vector3.up).magnitude > 2.1f)
                    {
                        done(false, $"Timed out region {route}: pos={motor.transform.position:F1} target={target:F1} steer={lastSteer:F1} remaining={Vector3.ProjectOnPlane(target - motor.transform.position, Vector3.up).magnitude:F1}m min={minDistance:F1}m walked={travelled:F1}m.");
                        yield break;
                    }
                    yield return null;
                    if (route == 0 && quests.RouteStage(0) < 3)
                    {
                        yield return CompleteSpool(motor, input, camera, quests);
                        if (quests.RouteStage(0) < 3)
                        {
                            done(false, $"Spool Meadow stopped at stage {quests.RouteStage(0)}. Paper Pinwheel prerequisite or interaction/landing failed.");
                            yield break;
                        }
                    }
                    else if ((route == 1 || route == 2) && quests.RouteStage(route) < 3)
                    {
                        yield return RainbowWaterRouteActions.Run(route, motor, input, camera, quests);
                        if (quests.RouteStage(route) < 3)
                        {
                            done(false, $"Region {route} stopped at stage {quests.RouteStage(route)} after continuous travel.");
                            yield break;
                        }
                    }
                    else if (route == 3 && quests.RouteStage(route) < 3)
                    {
                        yield return RainbowLanternRouteActions.Run(motor, input, camera, quests);
                        if (quests.RouteStage(route) < 3)
                        {
                            done(false, $"Lantern Basin stopped at stage {quests.RouteStage(route)} after continuous travel.");
                            yield break;
                        }
                    }
                }
                done(true, $"Completed {quests.RouteCount} regional quests continuously; walked {travelled:F1}m between regions.");
            }
            finally
            {
                input.DebugClear();
                Time.captureFramerate = previousRate;
            }
        }
        /// <summary>Exercise one real craft and signal interaction in a fresh isolated save.</summary>
        public static IEnumerator RunCastleChoice(SplatMotor motor, SplatInputReader input, Camera camera,
            bool bridge, Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || motor == null || input == null || camera == null)
            { done(false, "Isolated player required."); yield break; }
            var session = UnityEngine.Object.FindAnyObjectByType<LevelSession>();
            var gate = UnityEngine.Object.FindAnyObjectByType<CastlePowerGate>();
            var interactor = motor.GetComponent<SplatInteractor>();
            var registry = SecretWonderRegistry.Ensure();
            if (session == null || gate == null || interactor == null || gate.IsPowered)
            { done(false, "Fresh Castle gate required."); yield break; }
            string invention = bridge ? "craft_ribbon_bridge" : "craft_pinwheel_boost";
            string material = bridge ? "component_spring" : "material_rainbow_goo";
            string signalId = bridge ? CastlePowerGate.BridgeSignal : CastlePowerGate.PinwheelSignal;
            int previousRate = Time.captureFramerate;
            Time.captureFramerate = 30;
            try
            {
                yield return BuildFieldCraft(motor, input, camera, session, material, invention);
                if (!session.HasInvention(invention))
                { done(false, "Could not gather material and craft " + invention); yield break; }
                RainbowSignalPost post = null;
                foreach (var candidate in UnityEngine.Object.FindObjectsByType<RainbowSignalPost>())
                    if (candidate.PostId == signalId) { post = candidate; break; }
                if (post == null) { done(false, "Signal post missing."); yield break; }
                yield return WalkApproach(motor, input, camera, post.transform.position, () => interactor.CurrentFocus == post);
                if (interactor.CurrentFocus != post) { done(false, "Could not reach signal post."); yield break; }
                input.DebugPulseInteract();
                yield return null;
                float until = Time.time + 8f;
                while ((!registry.HasClaimed(signalId) || !gate.IsOpen) && Time.time < until) yield return null;
                string other = bridge ? CastlePowerGate.PinwheelSignal : CastlePowerGate.BridgeSignal;
                bool passed = registry.HasClaimed(signalId) && !registry.HasClaimed(other) && gate.IsPowered && gate.IsOpen;
                done(passed, $"Choice={invention}, repaired={registry.HasClaimed(signalId)}, other={registry.HasClaimed(other)}, gate open={gate.IsOpen}. Live gather, craft and repair.");
            }
            finally { input.DebugClear(); Time.captureFramerate = previousRate; }
        }

        private static IEnumerator BuildFieldCraft(SplatMotor motor, SplatInputReader input,
            Camera camera, LevelSession session, string materialId, string inventionId)
        {
            var inventory = motor.GetComponent<InventoryComponent>();
            var interactor = motor.GetComponent<SplatInteractor>();
            if (inventory == null || interactor == null) yield break;
            if (!inventory.Has(materialId))
            {
                CollectiblePickup pickup = null;
                float nearest = float.PositiveInfinity;
                foreach (var candidate in UnityEngine.Object.FindObjectsByType<CollectiblePickup>())
                {
                    if (candidate.Definition == null || candidate.Definition.Id != materialId) continue;
                    float distance = Vector3.Distance(candidate.transform.position, motor.transform.position);
                    if (distance < nearest) { nearest = distance; pickup = candidate; }
                }
                if (pickup == null) yield break;
                yield return WalkApproach(motor, input, camera, pickup.transform.position, () => inventory.Has(materialId));
                if (!inventory.Has(materialId)) yield break;
            }
            FieldCraftStation station = null;
            foreach (var candidate in UnityEngine.Object.FindObjectsByType<FieldCraftStation>())
                if (candidate.InventionIdForDiagnostics == inventionId) { station = candidate; break; }
            if (station == null) yield break;
            yield return WalkApproach(motor, input, camera, station.transform.position, () => interactor.CurrentFocus == station);
            if (interactor.CurrentFocus != station) yield break;
            input.DebugPulseInteract();
            yield return null;
            float deadline = Time.time + 12f;
            while (!session.HasInvention(inventionId) && Time.time < deadline) yield return null;
        }

        private static IEnumerator WalkApproach(SplatMotor motor, SplatInputReader input, Camera camera,
            Vector3 target, Func<bool> arrived)
        {
            float until = Time.time + 60f;
            while (!arrived() && Time.time < until)
            {
                var position = motor.transform.position;
                Vector3 steer = target;
                if (RainbowTrailNavigator.TryGetSteeringPoint(position, target, out var trailPoint)) steer = trailPoint;
                var dir = Vector3.ProjectOnPlane(steer - position, Vector3.up).normalized;
                var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                input.DebugSetMove(new Vector2(Vector3.Dot(dir, Vector3.Cross(Vector3.up, forward)), Vector3.Dot(dir, forward)));
                yield return null;
            }
            input.DebugSetMove(Vector2.zero);
        }

        private static IEnumerator CompleteSpool(SplatMotor motor, SplatInputReader input,
            Camera camera, RainbowExpanseQuests quests)
        {
            for (int step = quests.RouteStage(0); step < 3; step++)
            {
                var station = quests.RouteStation(0, step);
                if (station == null) yield break;
                var target = station.transform.position;
                float until = Time.time + 25f;
                while (Vector3.ProjectOnPlane(target - motor.transform.position, Vector3.up).magnitude > .75f
                    && Time.time < until)
                {
                    var dir = Vector3.ProjectOnPlane(target - motor.transform.position, Vector3.up).normalized;
                    var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                    var right = Vector3.Cross(Vector3.up, forward);
                    input.DebugSetMove(new Vector2(Vector3.Dot(dir, right), Vector3.Dot(dir, forward)));
                    yield return null;
                }
                input.DebugSetMove(Vector2.zero);
                if (quests.RouteStage(0) > step) continue;
                if (step == 1)
                {
                    var interactor = motor.GetComponent<SplatInteractor>();
                    if (interactor == null || interactor.CurrentFocus != station) yield break;
                    input.DebugPulseInteract();
                    yield return null;
                    yield return null;
                    // Enter the fitted pinwheel trigger with the live motor.
                    var dir = Vector3.ProjectOnPlane(target - motor.transform.position, Vector3.up).normalized;
                    var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                    input.DebugSetMove(new Vector2(Vector3.Dot(dir, Vector3.Cross(Vector3.up, forward)), Vector3.Dot(dir, forward)));
                }
                else if (step == 2)
                {
                    float groundedUntil = Time.time + 2f;
                    while (!motor.IsGrounded && Time.time < groundedUntil) yield return null;
                    input.DebugPulseJump();
                    float airborneUntil = Time.time + 2f;
                    while (motor.IsGrounded && Time.time < airborneUntil) yield return null;
                    input.DebugSetJumpHeld(false);
                    input.DebugSetMove(Vector2.down);
                    input.DebugPulseJump(false);
                    yield return null;
                    input.DebugSetMove(Vector2.zero);
                }
                until = Time.time + 4f;
                while (quests.RouteStage(0) == step && Time.time < until) yield return null;
                input.DebugSetMove(Vector2.zero);
                if (quests.RouteStage(0) == step) yield break;
            }
        }
    }
}
#endif
