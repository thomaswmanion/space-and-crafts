#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowCreekSurveyProbe
    {
        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera, Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || motor == null || input == null || camera == null)
            { done(false, "Isolated player required."); yield break; }
            var quest = UnityEngine.Object.FindAnyObjectByType<RainbowCreekSurveyQuest>();
            var stones = UnityEngine.Object.FindAnyObjectByType<RainbowWaystones>();
            var controller = motor.GetComponent<CharacterController>();
            var interactor = motor.GetComponent<SplatInteractor>();
            if (quest == null || stones == null || controller == null || interactor == null || quest.SurveyMask != 0)
            { done(false, "Fresh survey and waystones required."); yield break; }
            int rate = Time.captureFramerate;
            Time.captureFramerate = 30;
            try
            {
                bool crossed = false;
                string crossingReport = null;
                yield return RainbowPortableCrossingProbe.Run(motor, input, camera,
                    (ok, report) => { crossed = ok; crossingReport = report; });
                if (!crossed) { done(false, "Crossing prerequisite: " + crossingReport); yield break; }

                // Visit out of order to verify the survey accepts free exploration.
                foreach (int index in new[] { 2, 0, 1 })
                {
                    Vector3 target = quest.StationPosition(index);
                    float deadline = Time.time + 30f;
                    while ((quest.SurveyMask & (1 << index)) == 0 && Time.time < deadline)
                    {
                        var direction = Vector3.ProjectOnPlane(target - motor.transform.position, Vector3.up);
                        if (interactor.CurrentFocus == quest.Station(index))
                        {
                            input.DebugSetMove(Vector2.zero);
                            input.DebugPulseInteract();
                            yield return null;
                            yield return null;
                            continue;
                        }
                        if (direction.sqrMagnitude > .15f)
                        {
                            direction.Normalize();
                            var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                            input.DebugSetMove(new Vector2(Vector3.Dot(direction, Vector3.Cross(Vector3.up, forward)),
                                Vector3.Dot(direction, forward)));
                        }
                        else input.DebugSetMove(Vector2.zero);
                        yield return null;
                    }
                    input.DebugSetMove(Vector2.zero);
                    if ((quest.SurveyMask & (1 << index)) == 0)
                    { done(false, "Survey movement failed at station " + index); yield break; }
                }
                var before = PlayerProgressSave.Current;
                var loaded = PlayerProgressSave.Load();
                bool persisted = !ReferenceEquals(before, loaded) && PlayerProgressSave.GetFieldQuestStage(RainbowCreekSurveyQuest.RewardId) == 7
                    && loaded.claimedWonderIds != null && loaded.claimedWonderIds.Contains(RainbowCreekSurveyQuest.RewardId);
                if (!quest.IsComplete || !persisted)
                { done(false, "Survey completion or disk persistence failed."); yield break; }

                // Fresh saves need a previously unlocked return destination.
                if (!PlayerProgressSave.HasRainbowWaystone("rainbow_waystone_0"))
                {
                    var home = stones.StoneForDiagnostics(0);
                    if (home == null) { done(false, "Home waystone missing."); yield break; }
                    var homeApproach = home.position + Vector3.back * 1.5f;
                    if (!Physics.Raycast(homeApproach + Vector3.up * 10f, Vector3.down, out var homeHit, 25f,
                        SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
                    { done(false, "Home waystone approach missing."); yield break; }
                    float homeBottom = (controller.center.y - controller.height * .5f) * motor.transform.lossyScale.y;
                    controller.enabled = false;
                    motor.transform.position = homeHit.point + Vector3.up * (-homeBottom + controller.skinWidth + .1f);
                    controller.enabled = true;
                    motor.HardResetState();
                    Physics.SyncTransforms();
                    yield return null;
                    yield return null;
                    input.DebugPulseInteract();
                    yield return null;
                    yield return null;
                    if (!PlayerProgressSave.HasRainbowWaystone("rainbow_waystone_0"))
                    { done(false, "Home waystone activation failed."); yield break; }
                }
                var stone = stones.StoneForDiagnostics(RainbowWaystones.CreekIndex);
                if (stone == null) { done(false, "Creek waystone missing."); yield break; }
                var approach = stone.position + Vector3.back * 1.5f;
                if (!Physics.Raycast(approach + Vector3.up * 10f, Vector3.down, out var hit, 25f,
                    SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
                { done(false, "Waystone approach ground missing."); yield break; }
                float bottom = (controller.center.y - controller.height * .5f) * motor.transform.lossyScale.y;
                controller.enabled = false;
                motor.transform.position = hit.point + Vector3.up * (-bottom + controller.skinWidth + .1f);
                controller.enabled = true;
                motor.HardResetState();
                Physics.SyncTransforms();
                yield return null;
                yield return null;
                input.DebugPulseInteract();
                yield return null;
                yield return null;
                if (!PlayerProgressSave.HasRainbowWaystone("rainbow_waystone_" + RainbowWaystones.CreekIndex))
                { done(false, "Creek waystone activation failed."); yield break; }
                input.DebugPulseInteract();
                yield return null;
                yield return null;
                var destination = stones.StoneForDiagnostics(0);
                if (!stones.IsOpenForDiagnostics || destination == null || !stones.TravelForDiagnostics(0))
                { done(false, "Safe return failed."); yield break; }
                yield return null;
                float distance = Vector3.ProjectOnPlane(motor.transform.position - destination.position, Vector3.up).magnitude;
                if (distance < 2f || distance > 5f || stones.IsOpenForDiagnostics || !motor.enabled)
                { done(false, "Return landing or controls failed."); yield break; }
                done(true, "Crossing, three survey samples in reverse order, disk claim, creek waystone activation and safe return passed. Approaches staged; scene reload untested.");
            }
            finally
            {
                if (stones != null) stones.CloseForDiagnostics();
                input.DebugClear();
                Time.captureFramerate = rate;
            }
        }
    }
}
#endif
