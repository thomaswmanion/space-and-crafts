using System.Linq;
using UnityEngine;
var names = new[] { "ART_Checkpoint_Shelf", "ART_Checkpoint_GulchFar", "World1_CreekCraftWalkway", "World1_OpenLandscape", "ART_Checkpoint_CourtyardRing" };
return names.Select(n => {
    var g = GameObject.Find(n);
    if (g == null) return n + " missing";
    var c = g.GetComponent<Collider>();
    var mf = g.GetComponent<MeshFilter>();
    var colliderText = c != null ? c.bounds.ToString() : "none";
    var meshText = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds.ToString() : "none";
    return $"{n} pos={g.transform.position:F2} scale={g.transform.lossyScale:F2} collider={colliderText} mesh={meshText}";
}).ToArray();
