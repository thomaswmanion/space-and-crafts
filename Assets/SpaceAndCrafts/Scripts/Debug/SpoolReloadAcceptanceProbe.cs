#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Crafting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.Debugging
{
    public static class SpoolReloadAcceptanceProbe
    {
        public static IEnumerator Run(Action<bool, string> done)
        {
            if (!Application.isPlaying || !PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { done(false, "Isolated Play Mode required."); yield break; }
            var host = new GameObject("Isolated Spool reload probe");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.AddComponent<SpoolReloadRunner>().Begin(done);
        }
    }

    public sealed class SpoolReloadRunner : MonoBehaviour
    {
        private const string Id = "arrival_expanse_spool";
        private const string MaskId = Id + "_stations";
        private Action<bool, string> done;
        public void Begin(Action<bool, string> callback) { done = callback; StartCoroutine(Exercise()); }
        private void Finish(bool ok, string detail) { done?.Invoke(ok, detail); Destroy(gameObject); }

        private IEnumerator Exercise()
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || PlayerProgressSave.GetFieldQuestStage(MaskId) != 0
                || SceneManager.GetActiveScene().name != "RainbowWorld_Arrival")
            { Finish(false, "Fresh isolated Arrival required."); yield break; }
            ProgressSaveBridge.Ensure();
            PlayerProgressSave.RecordFieldQuestStage(MaskId, 5);
            PlayerProgressSave.Load();
            PlayerProgressSave.BeginContinueSession();
            var load = SceneManager.LoadSceneAsync("RainbowWorld_Arrival", LoadSceneMode.Single);
            if (load == null) { Finish(false, "Partial scene load failed."); yield break; }
            yield return load;
            yield return null;
            var partial = FindAnyObjectByType<RainbowExpanseQuests>();
            var partialLoom = FindAnyObjectByType<RainbowSpoolLoom>();
            bool partialOk = partialLoom != null && partialLoom.RestoredMask == 5 && partial != null && partial.RouteMask(0) == 5 && partial.RouteStage(0) == 2
                && partial.RouteStation(0, 1).transform.Find("QuestPinwheel") == null;
            if (!partialOk) { Finish(false, "Partial station state did not survive scene reload."); yield break; }
            PlayerProgressSave.RecordFieldQuestStage(MaskId, 7);
            SecretWonderRegistry.Ensure().TryClaim(Id);
            PlayerProgressSave.Load();
            PlayerProgressSave.BeginContinueSession();
            load = SceneManager.LoadSceneAsync("RainbowWorld_Arrival", LoadSceneMode.Single);
            if (load == null) { Finish(false, "Completed scene load failed."); yield break; }
            yield return load;
            yield return null;
            var complete = FindAnyObjectByType<RainbowExpanseQuests>();
            var pinwheel = complete != null ? complete.RouteStation(0, 1).transform.Find("QuestPinwheel") : null;
            var disk = PlayerProgressSave.Load();
            bool claimed = disk.claimedWonderIds != null && disk.claimedWonderIds.Contains(Id);
            var completeLoom = FindAnyObjectByType<RainbowSpoolLoom>();
            bool completeOk = completeLoom != null && completeLoom.RestoredMask == 7 && complete != null && complete.RouteMask(0) == 7 && complete.RouteStage(0) == 3
                && pinwheel != null && pinwheel.GetComponent<CraftPinwheelBoost>() != null;
            Finish(completeOk && claimed, $"Scene reloads: partial={partialOk}, completed pinwheel={completeOk}, disk claim={claimed}. Progress staged.");
        }
    }
}
#endif
