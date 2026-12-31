#if UNITY_EDITOR
using System;
using System.Reflection;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowJetPreviewProbe
    {
        public static void Run(Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { done(false, "Isolated session required."); return; }
            GameEvents.RaiseBuildCompleted(RainbowFieldPairInventions.JetId);
            var kit = UnityEngine.Object.FindAnyObjectByType<RainbowPortableCraftKit>();
            if (kit == null || kit.IsPlacing || !kit.BeginPlacement(RainbowFieldPairInventions.JetId))
            { done(false, "Jet placement unavailable."); return; }
            try
            {
                var field = typeof(RainbowPortableCraftKit).GetField("launchArc",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                var arc = field?.GetValue(kit) as LineRenderer;
                if (arc == null || arc.positionCount < 3)
                { done(false, "Launch arc missing."); return; }
                Vector3 first = arc.GetPosition(0);
                Vector3 middle = arc.GetPosition(arc.positionCount / 2);
                Vector3 last = arc.GetPosition(arc.positionCount - 1);
                float chordHeight = Mathf.Lerp(first.y, last.y, .5f);
                bool pass = !arc.useWorldSpace && last.z > middle.z && middle.z > first.z
                    && middle.y > chordHeight && arc.sharedMaterial != null;
                done(pass, $"Local arc samples {first:F2}, {middle:F2}, {last:F2}; curvature={middle.y - chordHeight:F3}. Placement geometry only.");
            }
            finally { kit.CancelPlacement(); }
        }
    }
}
#endif
