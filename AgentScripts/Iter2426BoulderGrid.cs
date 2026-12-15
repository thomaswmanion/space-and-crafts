using System.Linq;
using UnityEngine;
var points=new[]{new Vector2(11.5f,24.5f),new Vector2(11f,25f),new Vector2(11.5f,26.5f),new Vector2(12f,26.5f),new Vector2(10.8f,27.5f),new Vector2(12f,24f)};
var rows=new System.Collections.Generic.List<string>();
foreach(var q in points){var hits=Physics.RaycastAll(new Vector3(q.x,30,q.y),Vector3.down,60,~0,QueryTriggerInteraction.Ignore).Where(h=>h.collider&&h.normal.y>0.65f).OrderBy(h=>h.distance).ToArray();var near=Object.FindObjectsByType<Renderer>().Where(r=>r&&new Vector2(r.bounds.center.x-q.x,r.bounds.center.z-q.y).magnitude<4f).OrderBy(r=>new Vector2(r.bounds.center.x-q.x,r.bounds.center.z-q.y).magnitude).Take(5).Select(r=>$"{r.name}@{new Vector2(r.bounds.center.x,r.bounds.center.z)}d{new Vector2(r.bounds.center.x-q.x,r.bounds.center.z-q.y).magnitude:F1}");rows.Add($"{q}: {(hits.Length>0?$"ground={hits[0].collider.name} y={hits[0].point.y:F2} n={hits[0].normal.y:F2}":"NO GROUND")}; renderers={string.Join("/",near)}");}
return string.Join("\n",rows);
