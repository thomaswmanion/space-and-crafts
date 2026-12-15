using System.Linq;using UnityEngine;
var q=new Vector3(-3f,.25f,24f);var rs=Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude).Where(r=>r&&new Vector2(r.bounds.center.x-q.x,r.bounds.center.z-q.z).magnitude<4).OrderBy(r=>new Vector2(r.bounds.center.x-q.x,r.bounds.center.z-q.z).magnitude).Take(20);
return string.Join("\n",rs.Select(r=>$"{r.name} layer={r.gameObject.layer} @{r.bounds.center} d={new Vector2(r.bounds.center.x-q.x,r.bounds.center.z-q.z).magnitude:F1} bounds={r.bounds.size}"));
