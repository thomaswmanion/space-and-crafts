#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    /// <summary>Exercises live station actions in a non-sequential order in an isolated save.</summary>
    public static class SpoolMeadowAcceptanceProbe
    {
        private const string QuestId = "arrival_expanse_spool";
        private const string MaskId = "arrival_expanse_spool_stations";

        private static void Stage(SplatMotor motor, Vector3 point)
        {
            if (Physics.Raycast(point + Vector3.up * 20f, Vector3.down, out var hit, 45f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
                point.y = hit.point.y + .18f;
            var controller = motor.GetComponent<CharacterController>();
            controller.enabled = false;
            motor.transform.position = point;
            controller.enabled = true;
            motor.HardResetState();
            Physics.SyncTransforms();
        }

        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera, Action<bool, string> done)
        {
            var quests = UnityEngine.Object.FindAnyObjectByType<RainbowExpanseQuests>();
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || quests == null || motor == null
                || input == null || camera == null || motor.GetComponent<CharacterController>() == null
                || quests.RouteMask(0) != 0 || PlayerProgressSave.GetFieldQuestStage(MaskId) != 0)
            { done(false, "Fresh isolated Spool quest and player required."); yield break; }

            try
            {
                var pound = quests.RouteStation(0, 2);
                var visit = quests.RouteStation(0, 0);
                var fit = quests.RouteStation(0, 1);
                if (pound == null || visit == null || fit == null)
                { done(false, "Missing station."); yield break; }

                Stage(motor, pound.transform.position);
                float deadline = Time.time + 3f;
                while (!motor.IsGrounded && Time.time < deadline) yield return null;
                input.DebugPulseJump();
                deadline = Time.time + 2f;
                while (motor.IsGrounded && Time.time < deadline) yield return null;
                input.DebugSetJumpHeld(false);
                input.DebugSetMove(Vector2.down);
                input.DebugPulseJump(false);
                yield return null;
                input.DebugSetMove(Vector2.zero);
                deadline = Time.time + 5f;
                while (quests.RouteMask(0) == 0 && Time.time < deadline) yield return null;
                if (quests.RouteMask(0) != 4 || quests.RouteStage(0) != 1)
                { done(false, "Ground pound did not unlock the third station first."); yield break; }

                Stage(motor, visit.transform.position);
                deadline = Time.time + 4f;
                while (quests.RouteMask(0) != 5 && Time.time < deadline) yield return null;
                if (quests.RouteMask(0) != 5 || quests.RouteStage(0) != 2)
                { done(false, "Visit did not preserve the pound."); yield break; }

                GameEvents.RaiseBuildCompleted("craft_pinwheel_boost");
                Stage(motor, fit.transform.position + Vector3.back * 3f);
                fit.Interact(motor.gameObject);
                yield return new WaitForSeconds(.2f);
                Stage(motor, fit.transform.position + Vector3.forward * .5f);
                deadline = Time.time + 4f;
                while (quests.RouteMask(0) != 7 && Time.time < deadline) yield return null;
                bool claimed = SecretWonderRegistry.Ensure().HasClaimed(QuestId);
                bool saved = PlayerProgressSave.GetFieldQuestStage(MaskId) == 7;
                done(quests.RouteMask(0) == 7 && quests.RouteStage(0) == 3 && claimed && saved,
                    $"Pound, visit, fitted pinwheel: mask={quests.RouteMask(0)}, claim={claimed}, saved={saved}. Approaches staged; invention unlocked via event.");
            }
            finally { input.DebugClear(); }
        }
    }
}
#endif
