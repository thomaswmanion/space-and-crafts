#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class PaperwindAcceptanceProbe
    {
        private const string Id = "arrival_expanse_sails";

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
                || quests.RouteMask(1) != 0)
            { done(false, "Fresh isolated Paperwind required."); yield break; }
            try
            {
                var bridge = quests.RouteStation(1, 1);
                var visit = quests.RouteStation(1, 2);
                var water = quests.RouteStation(1, 0);
                if (bridge == null || visit == null || water == null)
                { done(false, "Missing stations."); yield break; }
                GameEvents.RaiseBuildCompleted("craft_ribbon_bridge");
                Stage(motor, bridge.transform.position + Vector3.back * 3f);
                bridge.Interact(motor.gameObject);
                yield return null;
                Stage(motor, bridge.transform.position + Vector3.back * 4.6f);
                float deadline = Time.time + 15f;
                while ((motor.transform.position - (bridge.transform.position + Vector3.forward * 4.3f)).magnitude > 1f
                    && quests.RouteMask(1) == 0 && Time.time < deadline)
                {
                    var dir = Vector3.ProjectOnPlane(bridge.transform.position + Vector3.forward * 4.3f - motor.transform.position, Vector3.up).normalized;
                    var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                    input.DebugSetMove(new Vector2(Vector3.Dot(dir, Vector3.Cross(Vector3.up, forward)), Vector3.Dot(dir, forward)));
                    yield return null;
                }
                input.DebugSetMove(Vector2.zero);
                if (quests.RouteMask(1) != 2) { done(false, "Bridge crossing did not complete first."); yield break; }
                Stage(motor, visit.transform.position);
                deadline = Time.time + 4f;
                while (quests.RouteMask(1) != 6 && Time.time < deadline) yield return null;
                if (quests.RouteMask(1) != 6) { done(false, "Visit did not preserve bridge."); yield break; }
                Stage(motor, water.transform.position + Vector3.back * 3f);
                deadline = Time.time + 10f;
                float nextShot = 0f;
                while (quests.RouteMask(1) != 7 && Time.time < deadline)
                {
                    var local = camera.transform.InverseTransformPoint(water.transform.position + Vector3.up * .85f);
                    float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                    float pitch = Mathf.Atan2(local.y, Mathf.Sqrt(local.x * local.x + local.z * local.z)) * Mathf.Rad2Deg;
                    input.DebugSetLook(new Vector2(Mathf.Clamp(yaw / 25f, -1f, 1f), Mathf.Clamp(pitch / 20f, -1f, 1f)));
                    if (Mathf.Abs(yaw) < 4f && Mathf.Abs(pitch) < 4f && Time.time >= nextShot)
                    { input.DebugPulseWaterGun(); nextShot = Time.time + .4f; }
                    yield return null;
                }
                bool saved = PlayerProgressSave.GetFieldQuestStage(Id + "_stations") == 7;
                bool claimed = SecretWonderRegistry.Ensure().HasClaimed(Id);
                done(quests.RouteMask(1) == 7 && saved && claimed,
                    $"Bridge, visit, water: mask={quests.RouteMask(1)}, saved={saved}, claim={claimed}. Approaches staged; bridge invention unlocked by event.");
            }
            finally { input.DebugClear(); }
        }
    }
}
#endif
