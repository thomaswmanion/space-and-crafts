#if UNITY_EDITOR
using SpaceAndCrafts.Core;
using SpaceAndCrafts.DebugTools;
using UnityEditor;
using UnityEngine;

namespace SpaceAndCrafts.EditorTools
{
    internal static class ArrivalRattleCameraApproachProbeMenu
    {
        [MenuItem("Space & Crafts/Attach Rattle Camera Approach Probe (Isolated Arrival Play Mode)")]
        private static void AttachProbe()
        {
            if (!EditorApplication.isPlaying)
            {
                Debug.LogError("[RattleCameraProbe] Start Space & Crafts/Preview Arrival (Isolated Save) first, then attach this probe during Play Mode.");
                return;
            }

            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                Debug.LogError("[RattleCameraProbe] Refused to run outside an isolated Arrival save session.");
                return;
            }

            if (Object.FindAnyObjectByType<ArrivalRattleCameraApproachProbe>() != null)
            {
                Debug.LogWarning("[RattleCameraProbe] Probe is already running.");
                return;
            }

            var host = new GameObject("~ArrivalRattleCameraApproachProbe");
            host.AddComponent<ArrivalRattleCameraApproachProbe>();
        }

        [MenuItem("Space & Crafts/Attach Rattle Camera Approach Probe (Isolated Arrival Play Mode)", true)]
        private static bool ValidateAttachProbe() => EditorApplication.isPlaying;
    }
}
#endif
