using UnityEngine;
var root = GameObject.Find("ART_ArrivalFjordBackdrop");
if (root == null) throw new System.Exception("Aurora root missing");
var changed = 0;
foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
{
    if (renderer != null && renderer.name.StartsWith("ART_ArrivalAurora_Aqua_")) { renderer.enabled = false; changed++; }
}
$"Disabled runtime Aqua aurora renderers: {changed}"
