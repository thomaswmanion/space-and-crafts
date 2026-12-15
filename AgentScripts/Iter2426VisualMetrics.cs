using System.Linq;
using UnityEngine;
var s=Object.FindObjectsByType<SpaceAndCrafts.AI.ScrapSpitter>().First(x=>x.name=="ART_ScrapSpitter_0");
var root=s.transform;
var lines=root.GetComponentsInChildren<Renderer>(true).Select(r=>$"{r.name} enabled={r.enabled} worldCenter={r.bounds.center} worldSize={r.bounds.size} localMesh={r.GetComponent<MeshFilter>()?.sharedMesh?.bounds.size} scale={r.transform.lossyScale}");
return $"visualRoot scale={root.lossyScale} aggregate={root.GetComponentsInChildren<Renderer>(true).Where(r=>r.enabled).Select(r=>r.bounds).Aggregate((a,b)=>{a.Encapsulate(b);return a;})}\n"+string.Join("\n",lines);
