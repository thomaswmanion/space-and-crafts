#if UNITY_EDITOR
using System.Collections.Generic;
using SpaceAndCrafts.Gameplay;
using UnityEditor;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowActivityDensityProbe
    {
        public static int LastActivityCount { get; private set; }
        [MenuItem("Space & Crafts/Measure Rainbow Activity Density")]
        public static void Measure()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[RainbowDensity] Run in Arrival Play Mode.");
                return;
            }
            var points = new List<Vector3>();
            var seen = new HashSet<MonoBehaviour>();
            void Add<T>() where T : MonoBehaviour
            {
                foreach (var obj in Object.FindObjectsByType<T>())
                {
                    if (obj.gameObject.scene.name != "RainbowWorld_Arrival" || !seen.Add(obj)) continue;
                    points.Add(obj.transform.position);
                }
            }
            Add<RainbowMaterialBendLab>();
            Add<RainbowSailLab>();
            Add<RainbowPressureLab>();
            Add<RainbowWaterWheelLab>();
            Add<RainbowTurbineSurvey>();
            Add<RainbowCounterweightCrossing>();
            Add<RainbowThreadLoom>();
            Add<RainbowSummitWindSurvey>();
            Add<RainbowCreekSurveyQuest>();
            Add<RainbowBreezewickQuest>();
            var wildlife = Object.FindAnyObjectByType<RainbowCraftWildlife>();
            if (wildlife != null)
                for (int i = 0; i < RainbowCraftWildlife.Count; i++)
                    if (wildlife.Subject(i) != null) points.Add(wildlife.Subject(i).transform.position);
            LastActivityCount = points.Count;
            var counts = new int[RainbowExpanseLandmarks.RegionCount];
            foreach (var p in points)
            {
                int best = 0;
                float min = float.MaxValue;
                for (int i = 0; i < counts.Length; i++)
                {
                    var d = p - RainbowExpanseLandmarks.RegionCenter(i);
                    float distance = d.x*d.x + d.z*d.z;
                    if (distance < min) { min = distance; best = i; }
                }
                counts[best]++;
            }
            var report = new System.Text.StringBuilder("[RainbowDensity] Activity roots=" + points.Count);
            for (int i = 0; i < counts.Length; i++)
            {
                var c = RainbowExpanseLandmarks.RegionCenter(i);
                float nearest = float.MaxValue;
                foreach (var p in points)
                    nearest = Mathf.Min(nearest, Vector2.Distance(new Vector2(c.x,c.z), new Vector2(p.x,p.z)));
                report.Append("\n").Append(RainbowExpanseLandmarks.RegionName(i))
                    .Append(": roots=").Append(counts[i]).Append(", center to nearest=")
                    .Append(nearest == float.MaxValue ? "none" : nearest.ToString("F1") + "m");
            }
            report.Append("\nCounts selected activity roots and individual wildlife only. Horizontal distances do not establish walkability or route density.");
            Debug.Log(report.ToString());
        }
    }
}
#endif
