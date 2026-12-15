using System.Linq;
using UnityEngine;
var cam=Camera.main;
var rows=Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r=>r.enabled&&r.gameObject.activeInHierarchy)
 .Select(r=>new{r,pt=cam.WorldToViewportPoint(r.bounds.center),d=Vector3.Distance(cam.transform.position,r.bounds.center)})
 .Where(x=>x.pt.z>0&&x.pt.x>0.4f&&x.pt.x<0.6f&&x.pt.y>0.3f&&x.pt.y<0.8f&&x.d<25f)
 .OrderBy(x=>x.d).Take(40).Select(x=>$"{x.r.name} root={x.r.transform.root.name} center={x.r.bounds.center} size={x.r.bounds.size} screen=({x.pt.x:F2},{x.pt.y:F2}) d={x.d:F1}");
return string.Join("\n",rows);
