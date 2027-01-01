#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowThreadLoomProbe
    {
        public static IEnumerator Run(Action<bool, string> done)
        {
            if (!Application.isPlaying || !PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { done(false, "Isolated Play Mode required."); yield break; }
            var loom = UnityEngine.Object.FindAnyObjectByType<RainbowThreadLoom>();
            if (loom == null) { done(false, "Thread loom clearing missing."); yield break; }
            bool wasContinuing = PlayerProgressSave.ShouldRestoreSessionProgress;
            GameObject parent = null;
            try
            {
                bool grounded = true;
                for (int i = 0; i < 3; i++)
                {
                    var p = loom.Target(i);
                    grounded &= Physics.Raycast(p + Vector3.up * 5f, Vector3.down, 12f,
                        SpaceAndCrafts.Player.SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore);
                }
                bool fresh = !loom.IsComplete && !loom.IsRunning;
                bool launch = loom.TryLaunch();
                bool duplicate = !loom.TryLaunch();
                float deadline = Time.realtimeSinceStartup + 12f;
                while (loom.IsRunning && Time.realtimeSinceStartup < deadline) yield return null;
                bool rejected = !loom.IsRunning && !loom.IsComplete;
                loom.InteractControl(0);
                bool cycled = loom.GuideDirection(0) == 1;
                loom.SetGuideForDiagnostics(1, 0);
                loom.SetGuideForDiagnostics(2, 2);
                bool launchedCorrect = loom.TryLaunch();
                deadline = Time.realtimeSinceStartup + 12f;
                while (loom.IsRunning && Time.realtimeSinceStartup < deadline) yield return null;
                bool complete = loom.IsComplete && !loom.IsRunning;
                var disk = PlayerProgressSave.Load();
                bool saved = disk.claimedWonderIds != null && disk.claimedWonderIds.Contains(RainbowThreadLoom.RewardId);
                PlayerProgressSave.BeginContinueSession();
                parent = new GameObject("Isolated loom reconstruction");
                RainbowThreadLoom.Create(parent.transform);
                var restored = parent.GetComponentInChildren<RainbowThreadLoom>();
                bool restoredClaim = restored != null && restored.IsComplete && restored.GuideDirection(0) == 1
                    && restored.GuideDirection(1) == 0 && restored.GuideDirection(2) == 2;
                done(grounded && fresh && launch && duplicate && rejected && cycled && launchedCorrect && complete && saved && restoredClaim,
                    $"Loom ground={grounded}, fresh={fresh}, launch={launch}, duplicate rejected={duplicate}, wrong route rejected={rejected}, cycle={cycled}, correct launch={launchedCorrect}, complete={complete}, saved={saved}, restored={restoredClaim}. Staged controls.");
            }
            finally
            {
                if (parent != null) UnityEngine.Object.Destroy(parent);
                if (!wasContinuing) PlayerProgressSave.BeginFreshSession();
            }
        }
    }
}
#endif
