#if UNITY_EDITOR
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.DebugTools
{
    /// <summary>Checks the return flow with an editor-only destination scene.</summary>
    public sealed class HubReturnAcceptanceProbe : MonoBehaviour
    {
        private const string Hub = "RainbowWorld_Arrival";
        private const string Destination = "World02_CorkscrewCanopy";
        private const string DestinationPath = "Assets/SpaceAndCrafts/Scenes/Worlds/World02_CorkscrewCanopy.unity";

        private IEnumerator Start()
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { Finish(false, "Isolated session required."); yield break; }
            PlayerProgressSave.RecordWorldComplete(Hub);
            PlayerProgressSave.RecordSpaceshipUnlocked(RainbowKingdomEndingDirector.ScoutshipId);
            var board = FindAnyObjectByType<RainbowHubRouteBoard>();
            bool boardBlocked = board != null && !board.TryGetTravelSceneName(out _, out _);
            // Later kingdoms are not enabled in the release catalog or build yet.
            // Load the authored scene in the editor to exercise the return path.
            EditorSceneManager.LoadSceneInPlayMode(DestinationPath, new LoadSceneParameters(LoadSceneMode.Single));
            float deadline = Time.realtimeSinceStartup + 30f;
            while (SceneManager.GetActiveScene().name != Destination && Time.realtimeSinceStartup < deadline)
                yield return null;
            if (SceneManager.GetActiveScene().name != Destination
                || FindAnyObjectByType<LevelFlowController>() == null)
            { Finish(false, "Editor destination or level flow unavailable."); yield break; }
            yield return null;
            GameEvents.RaiseLevelCompleted();
            deadline = Time.realtimeSinceStartup + 40f;
            while ((!LevelFlowController.LastHubReturnPlacedForDiagnostics
                || SceneManager.GetActiveScene().name != Hub) && Time.realtimeSinceStartup < deadline)
                yield return null;
            var motor = FindAnyObjectByType<SplatMotor>();
            board = FindAnyObjectByType<RainbowHubRouteBoard>();
            var gateway = FindAnyObjectByType<GatewayRevealPresenter>();
            bool near = motor != null && board != null
                && Vector3.ProjectOnPlane(motor.transform.position - board.transform.position, Vector3.up).magnitude < 10f;
            bool supported = motor != null && Physics.Raycast(motor.transform.position + Vector3.up,
                Vector3.down, out var hit, 4f, motor.GroundSupportMask, QueryTriggerInteraction.Ignore) && hit.normal.y >= .65f;
            var save = PlayerProgressSave.Load();
            bool saved = save != null && save.completedWorldIds.Contains(Hub)
                && save.completedWorldIds.Contains(Destination)
                && save.unlockedSpaceshipIds.Contains(RainbowKingdomEndingDirector.ScoutshipId);
            bool routes = gateway != null && gateway.AwakenedRouteVisualsActiveForDiagnostics
                && gateway.AwakenedRouteWorldIdsForDiagnostics.Count == 9;
            Finish(boardBlocked && SceneManager.GetActiveScene().name == Hub && near && supported && saved && routes,
                $"Catalog gate={boardBlocked}, editor-loaded destination, return placement={LevelFlowController.LastHubReturnPlacedForDiagnostics}, near board={near}, support={supported}, saved={saved}, routes={routes}.");
        }

        private void Finish(bool pass, string report)
        {
            Debug.Log($"[HubReturnAcceptance] {(pass ? "PASS" : "FAIL")}: {report}");
            ArrivalPlayModeSmokeBridge.NotifyFinished(pass, report);
            Destroy(gameObject);
        }
    }
}
#endif
