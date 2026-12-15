using System.Linq;
using UnityEngine;
var rs=Object.FindObjectsByType<Renderer>().Where(r=>r.enabled&&r.name.Contains("TrailFenceBunting"));
return string.Join("\n",rs.Select(r=>$"path={Path(r.transform)} layer={r.gameObject.layer} bounds={r.bounds} colliders={string.Join(",",r.GetComponentsInParent<Collider>().Select(c=>$"{c.name}:{c.gameObject.layer}:{c.bounds}"))}"));
string Path(Transform t){var s=t.name;while(t.parent!=null){t=t.parent;s=t.name+"/"+s;}return s;}
