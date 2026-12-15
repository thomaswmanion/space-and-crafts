using System.Linq;
using UnityEngine;
var cam=Camera.main;
return string.Join("\n",Object.FindObjectsByType<Renderer>().Where(r=>r.enabled&&Vector3.Distance(cam.transform.position,r.bounds.center)<12f)
 .OrderBy(r=>Vector3.Distance(cam.transform.position,r.bounds.center)).Take(60)
 .Select(r=>$"{r.name} root={r.transform.root.name} center={r.bounds.center} size={r.bounds.size} layer={r.gameObject.layer} d={Vector3.Distance(cam.transform.position,r.bounds.center):F2}"));
