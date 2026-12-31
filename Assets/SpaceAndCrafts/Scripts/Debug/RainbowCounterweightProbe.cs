#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowCounterweightProbe
    {
        [Serializable] private class IdData { public string id; }

        public static IEnumerator Run(Action<bool, string> done)
        {
            var crossing = UnityEngine.Object.FindAnyObjectByType<RainbowCounterweightCrossing>();
            var session = UnityEngine.Object.FindAnyObjectByType<LevelSession>();
            if (!Application.isPlaying || !PersistentStoragePaths.IsEditorIsolatedSessionActive
                || crossing == null || session == null || crossing.IsComplete
                || crossing.LeftPosition != 0 || crossing.RightLoaded)
            { done(false, "Fresh isolated Counterweight Crossing and session required."); yield break; }
            bool restoring = PlayerProgressSave.ShouldRestoreSessionProgress;
            GameObject parent = null;
            try
            {
                var p = crossing.TargetTransform.position;
                bool ground = false;
                foreach (var hit in Physics.RaycastAll(p + Vector3.up * 30f, Vector3.down, 70f))
                    if (hit.collider.GetComponentInParent<RainbowExpanseTerrain>() != null && hit.normal.y >= .72f)
                        ground = true;
                bool rejected = (session.HasCollectible(RainbowMaterialWorkshop.Fiber) || !crossing.LoadFiber())
                    && (session.HasCollectible(RainbowMaterialWorkshop.Iron) || !crossing.LoadIron());
                bool leverage = Mathf.Approximately(RainbowCounterweightCrossing.TorqueBalance(1, true), -.5f)
                    && Mathf.Approximately(RainbowCounterweightCrossing.TorqueBalance(2, true), 0f);
                Grant(session, RainbowMaterialWorkshop.Fiber);
                Grant(session, RainbowMaterialWorkshop.Iron);
                crossing.LoadFiber();
                bool inner = crossing.LeftPosition == 1 && !crossing.IsComplete && !crossing.RightLoaded;
                crossing.LoadIron();
                bool partial = crossing.LeftPosition == 1 && crossing.RightLoaded && !crossing.IsComplete
                    && PlayerProgressSave.GetFieldQuestStage(RainbowCounterweightCrossing.RewardId) == 5;
                crossing.LoadIron();
                bool reversible = !crossing.RightLoaded
                    && PlayerProgressSave.GetFieldQuestStage(RainbowCounterweightCrossing.RewardId) == 1;
                crossing.LoadIron();
                PlayerProgressSave.BeginContinueSession();
                parent = new GameObject("Isolated counterweight reconstruction");
                RainbowCounterweightCrossing.Create(parent.transform);
                var restored = parent.GetComponentInChildren<RainbowCounterweightCrossing>();
                bool reconstructed = restored != null && restored.LeftPosition == 1 && restored.RightLoaded
                    && !restored.IsComplete;
                if (restored != null) restored.LoadFiber();
                bool balanced = restored != null && restored.IsBalanced && !restored.IsComplete
                    && PlayerProgressSave.GetFieldQuestStage(RainbowCounterweightCrossing.RewardId) == 6;
                var visual = restored != null ? restored.GetComponentInChildren<RainbowCounterweightVisual>() : null;
                bool supported = balanced && visual != null && visual.HasWalkableDeck;
                if (supported)
                {
                    Physics.SyncTransforms();
                    for (float z = 1.5f; z <= 7f; z += .5f)
                    {
                        var pOnDeck = restored.transform.TransformPoint(new Vector3(0, 0, z));
                        bool hitDeck = false;
                        foreach (var hit in Physics.RaycastAll(pOnDeck + Vector3.up * 3f, Vector3.down, 6f))
                            if (!hit.collider.isTrigger && hit.collider.GetComponentInParent<RainbowCounterweightVisual>() == visual
                                && hit.normal.y >= .72f) hitDeck = true;
                        supported &= hitDeck;
                    }
                }
                bool completed = balanced && !restored.TryFinish(restored.transform.position)
                    && restored.TryFinish(restored.TargetTransform.position) && restored.IsComplete;
                var disk = PlayerProgressSave.Load();
                bool claimed = disk.claimedWonderIds != null
                    && disk.claimedWonderIds.Contains(RainbowCounterweightCrossing.RewardId);
                done(ground && rejected && leverage && inner && partial && reversible && reconstructed && balanced && supported && completed && claimed,
                    $"Counterweight ground={ground}, inventory={rejected}, leverage={leverage}, inner={inner}, partial={partial}, reversible={reversible}, restored={reconstructed}, balanced={balanced}, deck={supported}, crossing={completed}, saved={claimed}. Staged control and finish calls.");
            }
            finally
            {
                if (parent != null) UnityEngine.Object.Destroy(parent);
                if (!restoring) PlayerProgressSave.BeginFreshSession();
            }
            yield break;
        }

        private static void Grant(LevelSession session, string id)
        {
            if (session.HasCollectible(id)) return;
            var definition = ScriptableObject.CreateInstance<CollectibleDefinition>();
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new IdData { id = id }), definition);
            GameEvents.RaiseCollectibleAcquired(definition);
            UnityEngine.Object.Destroy(definition);
        }
    }
}
#endif
