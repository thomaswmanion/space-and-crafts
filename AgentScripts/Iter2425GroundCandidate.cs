using System.Linq;
using UnityEngine;
var points = new[]{new Vector2(-3.8f,30f),new Vector2(-4.8f,29.8f),new Vector2(-2.8f,30f),new Vector2(0f,30f),new Vector2(4f,30f),new Vector2(10f,30f)};
var foes=Object.FindObjectsByType<ScrapSpitter>();
var output=new System.Collections.Generic.List<string>();
foreach(var q in points){var hits=Physics.RaycastAll(new Vector3(q.x,40f,q.y),Vector3.down,80f).Where(h=>h.collider!=null&&!h.collider.isTrigger).OrderBy(h=>h.distance).Take(3).ToArray(); output.Add($"({q.x:F1},{q.y:F1}) => "+string.Join("; ",hits.Select(h=>$"{h.collider.name} y={h.point.y:F2} normal={h.normal.y:F2}")));}
output.Add("spitters="+string.Join(" | ",foes.Select(f=>$"{f.name}@{f.transform.position}")));
return string.Join("\n",output);
