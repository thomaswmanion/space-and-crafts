using UnityEngine;

var splat = GameObject.Find("Splat_TEMP");
if (splat == null)
{
    Debug.Log("ITER2283 splat root missing");
}
else
{
    Debug.Log($"ITER2283 SPLAT pos={splat.transform.position} forward={splat.transform.forward}");
    foreach (var t in splat.GetComponentsInChildren<Transform>(true))
    {
        if (t.name.Contains("Eye") || t.name.Contains("Pupil") || t.name.Contains("SplatVisual") || t.name.Contains("Meshy"))
            Debug.Log($"ITER2283 FACE {t.name} world={t.position} local={t.localPosition} scale={t.localScale} parent={(t.parent != null ? t.parent.name : "null")}");
    }
}
