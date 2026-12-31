#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowSummitWindSurveyProbe
    {
        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera, Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || motor == null || input == null || camera == null)
            { done(false, "Isolated save required."); yield break; }
            var survey = UnityEngine.Object.FindAnyObjectByType<RainbowSummitWindSurvey>();
            var kit = UnityEngine.Object.FindAnyObjectByType<RainbowPortableCraftKit>();
            if (survey == null || kit == null || survey.Progress != 0 || kit.ManagedCount != 0)
            { done(false, "Fresh survey and portable kit required."); yield break; }

            var controller = motor.GetComponent<CharacterController>();
            if (controller == null) { done(false, "Player controller required."); yield break; }
            var original = motor.transform.position;
            var rotation = motor.transform.rotation;
            bool enabled = controller.enabled;
            PortableCraftRecord placed = null;
            bool wasRestoring = PlayerProgressSave.ShouldRestoreSessionProgress;
            try
            {
                bool emptyRejected = !survey.TryMeasure(2);
                placed = kit.StagePlacementForAcceptance("rainbow_windcloth_lift",
                    survey.StationPosition(2) + Vector3.right * 12f);
                bool farRejected = placed != null && !survey.TryMeasure(2);
                kit.ClearStagedPlacementForAcceptance(placed);
                placed = kit.StagePlacementForAcceptance("rainbow_spring_span",
                    survey.StationPosition(2) + Vector3.right * 2f);
                yield return null;
                Physics.SyncTransforms();
                bool unusedRejected = placed != null && !survey.TryMeasure(2);
                bool spanUsed = false;
                yield return UseCraft(motor, input, camera, kit, placed, survey, 2, false, ok => spanUsed = ok);
                bool third = spanUsed && survey.TryMeasure(2) && survey.IsMeasured(2)
                    && survey.Progress == 1 && !survey.TryMeasure(2);
                kit.ClearStagedPlacementForAcceptance(placed);
                placed = null;
                var disk = PlayerProgressSave.Load();
                bool partialSaved = disk.fieldQuestProgress != null
                    && disk.fieldQuestProgress.Exists(e => e != null && e.id == RainbowSummitWindSurvey.RewardId && e.stage == 4);
                bool partialRestored = false;
                var parent = new GameObject("Isolated survey reconstruction");
                try
                {
                    PlayerProgressSave.BeginContinueSession();
                    RainbowSummitWindSurvey.Create(parent.transform);
                    var restored = parent.GetComponentInChildren<RainbowSummitWindSurvey>();
                    partialRestored = restored != null && restored.Progress == 1 && restored.IsMeasured(2)
                        && !restored.IsMeasured(0) && !restored.IsMeasured(1);
                }
                finally
                {
                    parent.SetActive(false);
                    UnityEngine.Object.Destroy(parent);
                    if (!wasRestoring) PlayerProgressSave.BeginFreshSession();
                }
                placed = kit.StagePlacementForAcceptance("rainbow_windcloth_lift",
                    survey.StationPosition(0) + Vector3.right * 2f);
                yield return null;
                Physics.SyncTransforms();
                bool liftUsed = false;
                yield return UseCraft(motor, input, camera, kit, placed, survey, 0, true, ok => liftUsed = ok);
                bool first = liftUsed && survey.TryMeasure(0) && survey.Progress == 2;
                kit.ClearStagedPlacementForAcceptance(placed);
                placed = kit.StagePlacementForAcceptance("rainbow_spring_span",
                    survey.StationPosition(1) + Vector3.right * 2f);
                yield return null;
                Physics.SyncTransforms();
                bool secondSpanUsed = false;
                yield return UseCraft(motor, input, camera, kit, placed, survey, 1, false, ok => secondSpanUsed = ok);
                bool second = secondSpanUsed && survey.TryMeasure(1) && survey.Progress == 3;
                disk = PlayerProgressSave.Load();
                bool claimed = disk.claimedWonderIds != null && disk.claimedWonderIds.Contains(RainbowSummitWindSurvey.RewardId);
                bool completeRestored = false;
                var completedParent = new GameObject("Isolated completed survey reconstruction");
                try
                {
                    PlayerProgressSave.BeginContinueSession();
                    RainbowSummitWindSurvey.Create(completedParent.transform);
                    var restored = completedParent.GetComponentInChildren<RainbowSummitWindSurvey>();
                    completeRestored = restored != null && restored.IsComplete && restored.Progress == 3
                        && restored.IsMeasured(0) && restored.IsMeasured(1) && restored.IsMeasured(2)
                        && !restored.TryMeasure(0);
                }
                finally
                {
                    completedParent.SetActive(false);
                    UnityEngine.Object.Destroy(completedParent);
                    if (!wasRestoring) PlayerProgressSave.BeginFreshSession();
                }

                done(emptyRejected && farRejected && unusedRejected && third && partialSaved && partialRestored && first && second && claimed && completeRestored,
                    $"Empty/far/unused rejected={emptyRejected}/{farRejected}/{unusedRejected}; physical span/lift/span={spanUsed}/{liftUsed}/{secondSpanUsed}; stations 2,0,1={third}/{first}/{second}; partial disk/reconstruction={partialSaved}/{partialRestored}; reward saved/reconstructed={claimed}/{completeRestored}. Placements staged.");
            }
            finally
            {
                input.DebugClear();
                controller.enabled = false;
                motor.transform.SetPositionAndRotation(original, rotation);
                motor.HardResetState();
                controller.enabled = enabled;
                Physics.SyncTransforms();
                if (placed != null) kit.ClearStagedPlacementForAcceptance(placed);
                if (!wasRestoring) PlayerProgressSave.BeginFreshSession();
            }
        }
        private static IEnumerator UseCraft(SplatMotor motor, SplatInputReader input, Camera camera,
            RainbowPortableCraftKit kit, PortableCraftRecord record, RainbowSummitWindSurvey survey,
            int index, bool lift, Action<bool> done)
        {
            if (record == null) { done(false); yield break; }
            CraftPinwheelBoost boost = null;
            CraftBridgeContraption span = null;
            foreach (var b in UnityEngine.Object.FindObjectsByType<CraftPinwheelBoost>())
                if (kit.OwnsPlacement(b.transform) && Vector3.Distance(b.transform.position, record.position) < .2f) boost = b;
            foreach (var b in UnityEngine.Object.FindObjectsByType<CraftBridgeContraption>())
                if (kit.OwnsPlacement(b.transform) && Vector3.Distance(b.transform.position, record.position) < .2f) span = b;
            if (lift ? boost == null : span == null) { done(false); yield break; }
            var controller = motor.GetComponent<CharacterController>();
            bool launched = false, crossed = false, sawDeck = false;
            Vector3 deckStart = Vector3.zero;
            bool onDeckPreviously = false;
            Action<SplatMotor> handler = m => { if (m == motor) launched = true; };
            if (boost != null) boost.Boosted += handler;
            try
            {
                Vector3 axis = lift ? Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized
                    : Vector3.ProjectOnPlane(span.transform.forward, Vector3.up).normalized;
                Vector3 start = record.position - axis * (lift ? 3f : 1.9f);
                if (Physics.Raycast(start + Vector3.up * 10f, Vector3.down, out var ground, 25f,
                    SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
                    start.y = ground.point.y + .12f;
                controller.enabled = false;
                motor.transform.position = start;
                controller.enabled = true;
                motor.HardResetState();
                Physics.SyncTransforms();
                float deadline = Time.time + 8f;
                while (Time.time < deadline && !survey.HasRecentUse(index))
                {
                    Vector3 feet = motor.transform.position;
                    feet.y = controller.bounds.min.y;
                    bool onDeck = !lift && motor.IsGrounded && Physics.Raycast(feet + Vector3.up * .2f,
                        Vector3.down, out var support, .8f, ~0, QueryTriggerInteraction.Ignore)
                        && support.transform.IsChildOf(span.transform);
                    if (onDeck && !onDeckPreviously && !crossed) deckStart = motor.transform.position;
                    if (onDeck && Mathf.Abs(Vector3.Dot(motor.transform.position - deckStart, axis)) >= 2.5f)
                        crossed = true;
                    sawDeck |= onDeck;
                    onDeckPreviously = onDeck;
                    var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                    var right = Vector3.ProjectOnPlane(camera.transform.right, Vector3.up).normalized;
                    input.DebugSetMove(new Vector2(Vector3.Dot(axis, right), Vector3.Dot(axis, forward)));
                    yield return null;
                }
                // Allow the survey's Update to observe the final grounded pose.
                yield return null;
                done(survey.HasRecentUse(index) && (lift ? launched : sawDeck));
            }
            finally
            {
                if (boost != null) boost.Boosted -= handler;
                input.DebugClear();
            }
        }

    }
}
#endif
