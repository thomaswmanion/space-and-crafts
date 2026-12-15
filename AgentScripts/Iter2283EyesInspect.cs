using System.Linq;
using UnityEngine;

var splat = GameObject.Find("Splat_TEMP");
var details = splat == null ? "SPLAT_ROOT_MISSING" : string.Join("\n", splat.GetComponentsInChildren<Transform>(true)
    .Where(t => t.name.Contains("Eye") || t.name.Contains("Pupil") || t.name.Contains("SplatVisual") || t.name.Contains("Meshy"))
    .Select(t => $"{t.name} local={t.localPosition} scale={t.localScale} parent={(t.parent != null ? t.parent.name : "null")}"));
details
