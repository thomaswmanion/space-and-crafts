#if UNITY_EDITOR
using SpaceAndCrafts.Core;
using SpaceAndCrafts.DebugTools;
using UnityEditor;
using UnityEngine;

namespace SpaceAndCrafts.EditorTools
{
    /// <summary>
    /// Starts the existing guarded Arrival preview and creates the test probe only
    /// after Play Mode begins, so the Arrival scene is never dirtied by injection.
    /// </summary>
    public static class ArrivalAtmosphereTeardownProbeMenu
    {
        private const string PreviewMenuPath = "Space & Crafts/Preview Arrival (Isolated Save)";
        private const string PendingKey = "SpaceAndCrafts.ArrivalAtmosphereTeardownProbe.Pending";

        [MenuItem("Space & Crafts/Run Arrival Atmosphere Teardown Probe (Isolated Save)")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("[ArrivalAtmosphereTeardown] Stop Play Mode before starting the isolated probe.");
                return;
            }

            SessionState.SetBool(PendingKey, true);
            HookPlayModeEvents();
            if (!EditorApplication.ExecuteMenuItem(PreviewMenuPath))
            {
                SessionState.SetBool(PendingKey, false);
                UnhookPlayModeEvents();
                Debug.LogError("[ArrivalAtmosphereTeardown] Could not start the guarded Arrival preview menu.");
                return;
            }

            EditorApplication.delayCall += CheckCancelledStart;
        }

        [InitializeOnLoadMethod]
        private static void RestorePendingHook()
        {
            if (SessionState.GetBool(PendingKey, false))
            {
                HookPlayModeEvents();
            }
        }

        private static void HookPlayModeEvents()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        private static void UnhookPlayModeEvents()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(PendingKey, false))
            {
                SessionState.SetBool(PendingKey, false);
                if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
                {
                    Debug.LogError("[ArrivalAtmosphereTeardown] Refused to run without the isolated-save guard.");
                    EditorApplication.ExitPlaymode();
                    return;
                }

                var host = new GameObject("~ArrivalAtmosphereTeardownProbe");
                Object.DontDestroyOnLoad(host);
                host.AddComponent<ArrivalAtmosphereTeardownProbe>();
                Debug.Log("[ArrivalAtmosphereTeardown] Probe attached to the running isolated Arrival session.");
                return;
            }

            if (state == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.SetBool(PendingKey, false);
                UnhookPlayModeEvents();
            }
        }

        private static void CheckCancelledStart()
        {
            if (!SessionState.GetBool(PendingKey, false)
                || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            SessionState.SetBool(PendingKey, false);
            UnhookPlayModeEvents();
            Debug.LogWarning("[ArrivalAtmosphereTeardown] Isolated preview did not enter Play Mode; no probe ran.");
        }
    }
}
#endif
