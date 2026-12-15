#if UNITY_EDITOR
using SpaceAndCrafts.DebugTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SpaceAndCrafts.EditorTools
{
    public static class World06PlayModeSmokeMenu
    {
        private const string ScenePath = "Assets/SpaceAndCrafts/Scenes/Worlds/World06_FrostedFilament.unity";
        private const string SessionKey = "SpaceAndCrafts.World06PlayModeSmoke";
        private const string PassKey = "SpaceAndCrafts.World06PlayModeSmoke.Pass";
        private const string DoneKey = "SpaceAndCrafts.World06PlayModeSmoke.Done";
        private const string ReportKey = "SpaceAndCrafts.World06PlayModeSmoke.Report";

        [MenuItem("Space & Crafts/Run World 06 PlayMode Smoke")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("[World06Smoke] Already in play mode.");
                return;
            }

            if (!System.IO.File.Exists(ScenePath))
            {
                Debug.LogError($"[World06Smoke] Missing scene: {ScenePath}");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }

            SessionState.SetBool(SessionKey, true);
            SessionState.SetBool(DoneKey, false);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void HookPlayMode()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            World06PlayModeSmokeBridge.Finished -= OnSmokeFinished;
            World06PlayModeSmokeBridge.Finished += OnSmokeFinished;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(SessionKey, false))
            {
                var host = new GameObject("~World06PlayModeSmoke");
                Object.DontDestroyOnLoad(host);
                host.AddComponent<World06PlayModeSmokeRunner>();
                return;
            }

            if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(DoneKey, false))
            {
                var pass = SessionState.GetBool(PassKey, false);
                var report = SessionState.GetString(ReportKey, string.Empty);
                SessionState.SetBool(DoneKey, false);
                SessionState.SetBool(SessionKey, false);
                if (pass)
                {
                    Debug.Log("[World06Smoke] Batch exit 0\n" + report);
                    EditorApplication.Exit(0);
                }
                else
                {
                    Debug.LogError("[World06Smoke] Batch exit 1\n" + report);
                    EditorApplication.Exit(1);
                }
            }
        }

        private static void OnSmokeFinished(bool pass, string report)
        {
            SessionState.SetBool(PassKey, pass);
            SessionState.SetString(ReportKey, report ?? string.Empty);
            SessionState.SetBool(DoneKey, true);
            SessionState.SetBool(SessionKey, false);
            if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
        }
    }
}
#endif
