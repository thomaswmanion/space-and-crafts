using System;
using System.Collections;
using System.Runtime.InteropServices;
using UnityEngine;

namespace SpaceAndCrafts.Core
{
    /// <summary>
    /// Requests durable writes for files in Application.persistentDataPath.
    /// WebGL keeps this filesystem in IndexedDB, so it needs an asynchronous
    /// Emscripten FS.syncfs call after managed file writes. Other platforms use
    /// their normal filesystem semantics and this helper is an explicit no-op.
    /// </summary>
    public static class PersistentStorageSync
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal", EntryPoint = "SAC_RequestPersistentDataSync")]
        private static extern void RequestWebGlSync(int immediate);

        [DllImport("__Internal", EntryPoint = "SAC_RequestPersistentDataSyncBarrier")]
        private static extern void RequestWebGlSyncBarrier(int requestId);

        [DllImport("__Internal", EntryPoint = "SAC_GetPersistentDataSyncBarrierResult")]
        private static extern int GetWebGlSyncBarrierResult(int requestId);

        [DllImport("__Internal", EntryPoint = "SAC_ForgetPersistentDataSyncBarrier")]
        private static extern void ForgetWebGlSyncBarrier(int requestId);
#endif

        private static int _nextBarrierRequestId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterFocusFlush()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            Application.focusChanged -= HandleFocusChanged;
            Application.focusChanged += HandleFocusChanged;
            Application.quitting -= FlushNow;
            Application.quitting += FlushNow;
#endif
        }

        /// <summary>Coalesces save calls; WebGL schedules an IndexedDB flush after a short idle window.</summary>
        public static void RequestSync()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                RequestWebGlSync(0);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[Space & Crafts] Could not request browser save sync: {ex.Message}");
            }
#endif
        }

        /// <summary>Best-effort immediate flush when a WebGL tab loses focus or the player quits.</summary>
        public static void FlushNow()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                RequestWebGlSync(1);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[Space & Crafts] Could not flush browser saves: {ex.Message}");
            }
#endif
        }

        /// <summary>
        /// Forces a WebGL IndexedDB flush and completes only after Emscripten
        /// reports the sync result. Ordinary saves remain coalesced/debounced.
        /// </summary>
        public static IEnumerator SyncDurably(Action<bool> completed, float timeoutSeconds = 10f)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            var requestId = unchecked(++_nextBarrierRequestId);
            if (requestId == 0)
            {
                requestId = unchecked(++_nextBarrierRequestId);
            }

            Exception requestException = null;
            try
            {
                RequestWebGlSyncBarrier(requestId);
            }
            catch (Exception ex)
            {
                requestException = ex;
            }

            if (requestException != null)
            {
                Debug.LogWarning($"[Space & Crafts] Could not request durable browser save sync: {requestException.Message}");
                completed?.Invoke(false);
                yield break;
            }

            var deadline = Time.realtimeSinceStartup + Mathf.Max(1f, timeoutSeconds);
            while (Time.realtimeSinceStartup < deadline)
            {
                var result = 0;
                Exception readException = null;
                try
                {
                    result = GetWebGlSyncBarrierResult(requestId);
                }
                catch (Exception ex)
                {
                    readException = ex;
                }

                if (readException != null)
                {
                    Debug.LogWarning($"[Space & Crafts] Could not read durable browser save result: {readException.Message}");
                    completed?.Invoke(false);
                    yield break;
                }

                if (result != 0)
                {
                    completed?.Invoke(result > 0);
                    yield break;
                }

                yield return null;
            }

            Exception forgetException = null;
            try
            {
                ForgetWebGlSyncBarrier(requestId);
            }
            catch (Exception ex)
            {
                forgetException = ex;
            }

            if (forgetException != null)
            {
                Debug.LogWarning($"[Space & Crafts] Could not clear timed-out browser save request: {forgetException.Message}");
            }

            completed?.Invoke(false);
#else
            completed?.Invoke(true);
            yield break;
#endif
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        private static void HandleFocusChanged(bool hasFocus)
        {
            if (!hasFocus)
            {
                FlushNow();
            }
        }
#endif
    }
}
