#if UNITY_EDITOR
using System;
using System.Reflection;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowVistaLabelProbe
    {
        public static void Run(Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { done(false, "Isolated session required."); return; }
            var station = UnityEngine.Object.FindAnyObjectByType<RainbowVistaTelescope>();
            var labelField = typeof(RainbowVistaTelescope).GetField("viewLabel",
                BindingFlags.NonPublic | BindingFlags.Instance);
            var label = station != null ? labelField?.GetValue(station) as TextMesh : null;
            if (station == null || label == null)
            { done(false, "Telescope or view label missing."); return; }
            int selected = station.SelectedRegion;
            float distance = Vector3.ProjectOnPlane(
                RainbowExpanseLandmarks.RegionCenter(selected) - (station.transform.position + Vector3.up * 1.48f),
                Vector3.up).magnitude;
            bool name = label.text.StartsWith(RainbowExpanseLandmarks.RegionName(selected).ToUpperInvariant(),
                StringComparison.Ordinal);
            bool range = label.text.Contains(Mathf.RoundToInt(distance) + " m");
            bool prompt = station.DisplayPrompt.Contains(RainbowExpanseLandmarks.RegionName(station.FirstRegion))
                && station.DisplayPrompt.Contains("Mark on atlas");
            done(name && range && prompt, $"Selected label name={name}, distance={range}, survey prompt={prompt}. Initial view only.");
        }
    }
}
#endif
