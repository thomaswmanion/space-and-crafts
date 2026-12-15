#if UNITY_EDITOR
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.DebugTools;
using UnityEditor;
using UnityEngine;

namespace SpaceAndCrafts.EditorTools
{
    internal static class ArrivalMiteManualCameraCaptureProbeMenu
    {
        private const string MenuPath =
            "Space & Crafts/Attach Manual Mite Camera Capture Probe (Isolated Arrival Play Mode)";

        [MenuItem(MenuPath)]
        private static void AttachProbe()
        {
            if (!EditorApplication.isPlaying)
            {
                Debug.LogError("[MiteManualCameraCapture] Start Preview Arrival (Isolated Save) first.");
                return;
            }

            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                Debug.LogError("[MiteManualCameraCapture] Refused outside an isolated Arrival save session.");
                return;
            }

            if (Object.FindAnyObjectByType<ArrivalMiteManualCameraCaptureProbe>() != null)
            {
                Debug.LogWarning("[MiteManualCameraCapture] Probe is already attached.");
                return;
            }

            var host = new GameObject("~ArrivalMiteManualCameraCaptureProbe");
            host.AddComponent<ArrivalMiteManualCameraCaptureProbe>();
        }

        [MenuItem(MenuPath, true)]
        private static bool ValidateAttachProbe() => EditorApplication.isPlaying;
    }
}
#endif