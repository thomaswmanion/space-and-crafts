using System.Linq;
using UnityEngine;
var cam=Camera.main;
var rows=Object.FindObjectsByType<Renderer>().Where(r=>r.enabled&&r.gameObject.activeInHierarchy&&r.transform.root.name.Contains("Splat"))
 .Select(r=>$"{r.name} center={r.bounds.center} p={cam.WorldToViewportPoint(r.bounds.center)} size={r.bounds.size}").ToArray();
return string.Join("\n",rows.Take(15));
