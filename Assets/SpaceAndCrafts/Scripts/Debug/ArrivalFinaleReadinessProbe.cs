#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.Debugging
{
    // Non-mutating readiness check. The existing ArrivalBossEndingAcceptanceProbe
    // exercises physical hits, the rescue sequence and saved unlocks separately.
    public static class ArrivalFinaleReadinessProbe
    {
        public static IEnumerator Run(Action<bool, string> done)
        {
            if (!Application.isPlaying || !PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                done(false, "Isolated Play Mode required.");
                yield break;
            }
            yield return null;
            if (SceneManager.GetActiveScene().name != "RainbowWorld_Arrival")
            {
                done(false, "Rainbow Arrival scene required.");
                yield break;
            }
            var boss = UnityEngine.Object.FindAnyObjectByType<ScrapStormSentinel>();
            var ending = UnityEngine.Object.FindAnyObjectByType<RainbowKingdomEndingDirector>();
            var relay = boss != null ? boss.GetComponentInChildren<BossWeakPoint>(true) : null;
            if (boss == null || ending == null || relay == null)
            {
                done(false, "Missing boss, relay or ending director.");
                yield break;
            }
            var collider = relay.GetComponent<Collider>();
            bool fresh = boss.CurrentHitsForVisuals == 0 && boss.CurrentPhaseForVisuals == 1
                && !boss.IsDefeatedForDiagnostics;
            bool relaySafe = !relay.IsExposed && collider != null && collider.isTrigger && !collider.enabled;
            bool sceneReady = ending.HasCompleteSceneReferencesForDiagnostics
                && ending.KingVisibleForDiagnostics && ending.RestraintVisibleForDiagnostics
                && !ending.ScoutshipVisibleForDiagnostics && !ending.RescueStartedForDiagnostics;
            done(fresh && relaySafe && sceneReady && boss.HitsToDefeatForVisuals >= 3,
                $"Fresh boss={fresh}, dormant relay={relaySafe}, captive and reward setup={sceneReady}, required hits={boss.HitsToDefeatForVisuals}. Rescue sequence and physical hits not exercised.");
        }
    }
}
#endif
