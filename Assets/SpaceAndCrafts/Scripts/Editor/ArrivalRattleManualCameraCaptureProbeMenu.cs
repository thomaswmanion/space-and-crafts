#if UNITY_EDITOR
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.DebugTools;
using UnityEditor;
using UnityEngine;

namespace SpaceAndCrafts.EditorTools
{
    internal static class ArrivalRattleManualCameraCaptureProbeMenu
    {
        private const string MenuPath =
            "Space & Crafts/Attach Manual Rattle Camera Capture Probe (Isolated Arrival Play Mode)";

        [MenuItem(MenuPath)]
        private static void AttachProbe()
        {
            if (!EditorApplication.isPlaying)
            {
                Debug.LogError("[RattleManualCameraCapture] Start Preview Arrival (Isolated Save) first.");
                return;
            }

            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                Debug.LogError("[RattleManualCameraCapture] Refused outside an isolated Arrival save session.");
                return;
            }

            if (Object.FindAnyObjectByType<ArrivalRattleManualCameraCaptureProbe>() != null)
            {
                Debug.LogWarning("[RattleManualCameraCapture] Probe is already attached.");
                return;
            }

            var host = new GameObject("~ArrivalRattleManualCameraCaptureProbe");
            host.AddComponent<ArrivalRattleManualCameraCaptureProbe>();
        }

        [MenuItem(MenuPath, true)]
        private static bool ValidateAttachProbe() => EditorApplication.isPlaying;
    }
}
#endif
