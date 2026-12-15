using System.Collections.Generic;
using UnityEngine;
var landscape = GameObject.Find("World1_OpenLandscape");
var collider = landscape != null ? landscape.GetComponent<MeshCollider>() : null;
if (collider == null) return "missing landscape mesh collider";
var rows = new List<string>();
foreach (var z in new[] { 29.5f, 31.5f, 33.05f, 35.5f, 36.8f }) {
    var row = new System.Text.StringBuilder($"z={z:F2}: ");
    for (var x=-12f; x<=12f; x+=2f) {
        if (collider.Raycast(new Ray(new Vector3(x,20f,z),Vector3.down),out var hit,40f)) row.Append($"{x:F0}:{hit.point.y:F1} ");
        else row.Append($"{x:F0}:-- ");
    }
    rows.Add(row.ToString());
}
return string.Join("\n",rows);
