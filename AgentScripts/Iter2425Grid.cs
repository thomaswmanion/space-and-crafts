using System.Linq;using UnityEngine;
var coords=new[]{new Vector2(-3f,22f),new Vector2(-3f,24f),new Vector2(-3f,26f),new Vector2(-3f,28f),new Vector2(3f,22f),new Vector2(3f,24f),new Vector2(3f,26f),new Vector2(3f,28f),new Vector2(-4f,20f),new Vector2(4f,20f)};
var cs=Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude);
var lines=new System.Collections.Generic.List<string>();
foreach(var q in coords){var floor=Physics.RaycastAll(new Vector3(q.x,40,q.y),Vector3.down,80).Where(h=>h.collider&&!h.collider.isTrigger).OrderBy(h=>h.distance).FirstOrDefault();var near=cs.Where(c=>c&&!c.isTrigger&&new Vector2(c.bounds.center.x-q.x,c.bounds.center.z-q.y).magnitude<2.5f).OrderBy(c=>new Vector2(c.bounds.center.x-q.x,c.bounds.center.z-q.y).magnitude).Take(3).Select(c=>$"{c.name}@{new Vector2(c.bounds.center.x,c.bounds.center.z)} d{new Vector2(c.bounds.center.x-q.x,c.bounds.center.z-q.y).magnitude:F1}");lines.Add($"{q}: ground={floor.collider?.name} y={floor.point.y:F2}; nearby={string.Join("/",near)}");}
return string.Join("\n",lines);
