#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    /// <summary>Run each choice in its own fresh isolated session.</summary>
    public static class RainbowBreezewickQuestProbe
    {
        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, int choice, Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || (choice != 1 && choice != 2))
            { done(false, "An isolated session and choice 1 or 2 are required."); yield break; }
            var quest = UnityEngine.Object.FindAnyObjectByType<RainbowBreezewickQuest>();
            var controller = motor != null ? motor.GetComponent<CharacterController>() : null;
            var interactor = motor != null ? motor.GetComponent<SplatInteractor>() : null;
            var session = UnityEngine.Object.FindAnyObjectByType<LevelSession>();
            var camera = Camera.main;
            if (quest == null || controller == null || interactor == null || input == null || session == null || camera == null)
            { done(false, "Missing quest, session, player or camera."); yield break; }
            if (quest.Stage != 0 || quest.Choice != 0)
            { done(false, "Fresh quest required for each branch."); yield break; }

            int previousRate = Time.captureFramerate;
            Time.captureFramerate = 30;
            try
            {
                yield return StageAt(motor, controller, quest.Request.transform.position);
                yield return null;
                yield return null;
                if (interactor.CurrentFocus != quest.Request)
                { done(false, "Request focus missing: " + interactor.LastInteractTargetForDiagnostics); yield break; }
                input.DebugPulseInteract();
                yield return null;
                yield return null;
                if (quest.Stage != 1 || quest.Choice != 0)
                { done(false, "Request did not advance to choice."); yield break; }

                var pad = choice == 1 ? quest.LiftChoice : quest.SpanChoice;
                yield return StageAt(motor, controller, pad.transform.position);
                yield return null;
                yield return null;
                if (interactor.CurrentFocus != pad)
                { done(false, "Choice focus missing: " + interactor.LastInteractTargetForDiagnostics); yield break; }
                string blueprint = choice == 1 ? RainbowBreezewickQuest.LiftBlueprint : RainbowBreezewickQuest.SpanBlueprint;
                if (!session.HasInvention(blueprint))
                {
                    input.DebugPulseInteract();
                    yield return null;
                    yield return null;
                    if (quest.Choice != 0 || quest.Stage != 1)
                    { done(false, "Locked choice was accepted."); yield break; }
                    // Stage blueprint ownership. Workshop probes cover crafting itself.
                    GameEvents.RaiseBuildCompleted(blueprint);
                }
                input.DebugPulseInteract();
                yield return null;
                yield return null;
                if (quest.Choice != choice)
                { done(false, $"Choice {choice} did not register."); yield break; }

                Vector3 center;
                if (choice == 1)
                {
                    if (quest.Lift == null) { done(false, "Lift missing."); yield break; }
                    center = quest.Lift.transform.position;
                }
                else
                {
                    if (quest.Span == null) { done(false, "Span missing."); yield break; }
                    center = quest.Span.transform.position;
                }
                // Stage the approach on land, then use the normal movement input to
                // enter the lift or cross the deployed span in its forward direction.
                Vector3 forward = choice == 1 ? Vector3.ProjectOnPlane(quest.Lift.transform.forward, Vector3.up).normalized
                    : Vector3.ProjectOnPlane(quest.Span.transform.forward, Vector3.up).normalized;
                yield return StageAt(motor, controller, center - forward * (choice == 1 ? 3.4f : 4.2f));
                yield return null;
                yield return Walk(motor, input, camera, center + forward * (choice == 1 ? .5f : 3.2f), quest);
                float deadline = Time.time + 3f;
                while (quest.Stage != 2 && Time.time < deadline) yield return null;

                var loaded = PlayerProgressSave.Load();
                bool saved = loaded.claimedWonderIds != null && loaded.claimedWonderIds.Contains(RainbowBreezewickQuest.RewardId);
                bool savedChoice = loaded.fieldQuestProgress != null && loaded.fieldQuestProgress.Exists(
                    entry => entry.id == RainbowBreezewickQuest.RewardId && entry.stage == 2 && entry.dialAngle == choice);
                bool wasRestoring = PlayerProgressSave.ShouldRestoreSessionProgress;
                bool restored;
                PlayerProgressSave.BeginContinueSession();
                try { restored = SecretWonderRegistry.Ensure().RestoreSavedClaim(RainbowBreezewickQuest.RewardId); }
                finally { if (!wasRestoring) PlayerProgressSave.BeginFreshSession(); }
                done(quest.Stage == 2 && quest.Choice == choice && saved && savedChoice && restored,
                    $"Breezewick choice={quest.Choice}, stage={quest.Stage}, disk claim={saved}, disk choice={savedChoice}, restored claim={restored}. Approach and blueprint staged; scene reconstruction untested.");
            }
            finally
            {
                input.DebugClear();
                Time.captureFramerate = previousRate;
            }
        }

        private static IEnumerator StageAt(SplatMotor motor, CharacterController controller, Vector3 point)
        {
            if (Physics.Raycast(point + Vector3.up * 25f, Vector3.down, out var hit, 60f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)) point.y = hit.point.y;
            float bottom = (controller.center.y - controller.height * .5f) * motor.transform.lossyScale.y;
            controller.enabled = false;
            motor.transform.position = point + Vector3.up * (-bottom + controller.skinWidth + .1f);
            controller.enabled = true;
            motor.HardResetState();
            Physics.SyncTransforms();
            yield return null;
        }

        private static IEnumerator Walk(SplatMotor motor, SplatInputReader input, Camera camera, Vector3 target,
            RainbowBreezewickQuest quest)
        {
            float deadline = Time.time + 12f;
            while (quest.Stage != 2 && Time.time < deadline &&
                Vector3.ProjectOnPlane(target - motor.transform.position, Vector3.up).magnitude > .45f)
            {
                var direction = Vector3.ProjectOnPlane(target - motor.transform.position, Vector3.up).normalized;
                var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                var right = Vector3.Cross(Vector3.up, forward);
                input.DebugSetMove(new Vector2(Vector3.Dot(direction, right), Vector3.Dot(direction, forward)));
                yield return null;
            }
            input.DebugSetMove(Vector2.zero);
        }
    }
}
#endif
