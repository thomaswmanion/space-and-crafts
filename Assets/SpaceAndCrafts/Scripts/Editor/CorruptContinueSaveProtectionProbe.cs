#if UNITY_EDITOR
using System;
using System.IO;
using SpaceAndCrafts.Core;
using UnityEditor;
using UnityEngine;

namespace SpaceAndCrafts.EditorTools
{
    /// <summary>
    /// Regression probe for an occupied slot whose primary, staged, and backup
    /// progress files are unreadable. All writes stay under the isolated Temp root.
    /// </summary>
    public static class CorruptContinueSaveProtectionProbe
    {
        [MenuItem("Space & Crafts/Run Corrupt Continue Save Protection Probe")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("[SaveIntegrityProbe] Refusing to run while Play Mode is active.");
                return;
            }

            if (PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                Debug.LogError("[SaveIntegrityProbe] Another isolated save session is active; no files were changed.");
                return;
            }

            var previousBoundSlot = PlayerProgressSave.BoundSlotForEditorTesting;
            var previousRestoreSession = PlayerProgressSave.ShouldRestoreSessionProgress;
            var previousProgressCache = PlayerProgressSave.CaptureEditorCacheJsonForTesting();
            var previousIndexCache = GameSlotStore.CaptureEditorIndexCacheJsonForTesting();
            var projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var runId = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + "-" + Guid.NewGuid().ToString("N");
            var isolatedRoot = Path.Combine(projectRoot, "Temp", "ArrivalFreshSaveAcceptance", "CorruptContinue-" + runId);
            var sessionStarted = false;

            try
            {
                PersistentStoragePaths.BeginEditorIsolatedSession(isolatedRoot);
                sessionStarted = true;

                GameSlotStore.LoadIndex();
                var index = GameSlotStore.Index;
                index.activeSlot = 2;
                index.slots[0] = new GameSlotMeta
                {
                    occupied = true,
                    displayName = "Corruption Probe Slot",
                    lastPlayedWorldId = "RainbowWorld_Arrival",
                    sparkCount = 12,
                    lastPlayedUtc = "probe"
                };

                if (!GameSlotStore.SaveIndex())
                {
                    throw new IOException("Could not seed the isolated slot index.");
                }

                var indexPath = GameSlotStore.IndexPath;
                var progressPath = GameSlotStore.SlotProgressPath(0);
                if (!PersistentStoragePaths.IsWithinRoot(indexPath)
                    || !PersistentStoragePaths.IsWithinRoot(progressPath))
                {
                    throw new IOException("Probe save paths escaped the isolated root.");
                }

                const string corruptContents = "{ this is deliberately not valid progress json";
                File.WriteAllText(progressPath, corruptContents);
                var indexBefore = File.ReadAllBytes(indexPath);
                var progressBefore = File.ReadAllBytes(progressPath);

                var sentinelCache = JsonUtility.ToJson(new PlayerProgressData { sparkCount = 77 });
                PlayerProgressSave.RestoreEditorSessionStateForTesting(2, false, sentinelCache);
                var cacheBefore = PlayerProgressSave.CaptureEditorCacheJsonForTesting();

                var continued = GameSlotStore.ContinueSlot(0);
                var cacheAfter = PlayerProgressSave.CaptureEditorCacheJsonForTesting();
                var indexAfter = File.ReadAllBytes(indexPath);
                var progressAfter = File.ReadAllBytes(progressPath);
                var stillPreserved = !continued
                    && GameSlotStore.Index.activeSlot == 2
                    && GameSlotStore.Index.slots[0].occupied
                    && GameSlotStore.Index.slots[0].displayName == "Corruption Probe Slot"
                    && PlayerProgressSave.BoundSlotForEditorTesting == 2
                    && !PlayerProgressSave.ShouldRestoreSessionProgress
                    && cacheBefore == cacheAfter
                    && BytesEqual(indexBefore, indexAfter)
                    && BytesEqual(progressBefore, progressAfter);

                if (!stillPreserved)
                {
                    throw new InvalidOperationException("Corrupt Continue changed slot metadata, session binding, cache, or save bytes.");
                }

                Debug.Log($"[SaveIntegrityProbe] PASS: Continue rejected the unreadable occupied slot and preserved index, progress bytes, bound slot, and cache. Isolated root: {isolatedRoot}");
            }
            catch (Exception exception)
            {
                Debug.LogError("[SaveIntegrityProbe] FAIL: " + exception);
            }
            finally
            {
                if (sessionStarted)
                {
                    PersistentStoragePaths.EndEditorIsolatedSession();
                }

                GameSlotStore.RestoreEditorIndexCacheForTesting(previousIndexCache);
                PlayerProgressSave.RestoreEditorSessionStateForTesting(
                    previousBoundSlot, previousRestoreSession, previousProgressCache);
            }
        }

        private static bool BytesEqual(byte[] left, byte[] right)
        {
            if (left == null || right == null || left.Length != right.Length)
            {
                return false;
            }

            for (var i = 0; i < left.Length; i++)
            {
                if (left[i] != right[i])
                {
                    return false;
                }
            }

            return true;
        }
    }
}
#endif
