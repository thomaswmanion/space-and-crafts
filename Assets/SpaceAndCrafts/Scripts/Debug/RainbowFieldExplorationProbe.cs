#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowFieldExplorationProbe
    {
        private static void Stage(SplatMotor motor, Vector3 position)
        {
            var controller = motor.GetComponent<CharacterController>();
            controller.enabled = false;
            motor.transform.position = position;
            controller.enabled = true;
            motor.HardResetState();
            Physics.SyncTransforms();
        }

        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera, Action<bool,string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || motor == null || input == null || camera == null)
            { done(false, "Isolated player required."); yield break; }
            var respawn = motor.GetComponent<PlayerRespawn>();
            var interactor = motor.GetComponent<SplatInteractor>();
            var kit = UnityEngine.Object.FindAnyObjectByType<RainbowPortableCraftKit>();
            var stops = UnityEngine.Object.FindObjectsByType<RainbowExpanseRestStop>();
            if (respawn == null || interactor == null || kit == null || stops.Length != RainbowExpanseLandmarks.RegionCount)
            { done(false, $"Field components missing or rest stops incomplete: {stops.Length}."); yield break; }
            try
            {
                int activated = 0;
                string stopFailure = "";
                foreach (var stop in stops)
                {
                    Stage(motor, stop.transform.position + Vector3.right * .8f + Vector3.up * .15f);
                    float deadline = Time.time + 3f;
                    while (interactor.CurrentFocus != stop && Time.time < deadline) yield return null;
                    if (interactor.CurrentFocus != stop)
                    {
                        stopFailure = $"Focus missing at {stop.name}; selected={interactor.CurrentFocus?.name ?? "none"}, distance={Vector3.Distance(motor.transform.position, stop.transform.position):F2}.";
                        break;
                    }
                    input.DebugPulseInteract();
                    deadline = Time.time + 3f;
                    while (Vector3.Distance(respawn.CheckpointPosition, stop.transform.position + Vector3.right * 2f) > 1f
                        && Time.time < deadline) yield return null;
                    if (Vector3.Distance(respawn.CheckpointPosition, stop.transform.position + Vector3.right * 2f) > 1f)
                    { stopFailure = "Checkpoint rejected at " + stop.name; break; }
                    activated++;
                    input.DebugClear();
                }
                const string id = RainbowFieldPairInventions.SlingId;
                GameEvents.RaiseBuildCompleted(id);
                Stage(motor, Vector3.up * 10000f);
                bool unsupported = kit.BeginPlacement(id) && !kit.PreviewValid
                    && !string.IsNullOrEmpty(kit.PlacementHint) && !kit.ConfirmPlacement();
                kit.CancelPlacement();
                var p = RainbowMaterialWorkshop.Ground(-490f, 65f);
                if (Physics.Raycast(p + Vector3.up * 15f, Vector3.down, out var hit, 40f,
                    SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)) p.y = hit.point.y + .1f;
                Stage(motor, p);
                bool begun = kit.BeginPlacement(id);
                yield return null;
                bool supported = begun && kit.PreviewValid && !string.IsNullOrEmpty(kit.PlacementHint);
                done(activated == stops.Length && unsupported && supported,
                    $"Rest checkpoints via interact={activated}/{stops.Length}; unsupported guidance={unsupported}, supported guidance={supported}. Staged approaches. {stopFailure}");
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
