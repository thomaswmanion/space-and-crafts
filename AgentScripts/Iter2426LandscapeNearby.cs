using System.Linq;
using UnityEngine;
var s=Object.FindObjectsByType<SpaceAndCrafts.AI.ScrapSpitter>().First(x=>x.name=="ART_ScrapSpitter_0");
var p=Object.FindObjectsByType<SpaceAndCrafts.Player.SplatMotor>().First();
var items=Object.FindObjectsByType<Renderer>().Where(r=>Vector3.Distance(r.bounds.center,s.transform.position)<8).OrderBy(r=>Vector3.Distance(r.bounds.center,s.transform.position)).Take(35).Select(r=>$"{r.name} pos={r.bounds.center} size={r.bounds.size} d={Vector3.Distance(r.bounds.center,s.transform.position):F1}");
return $"splat={p.transform.position} spitter={s.transform.position}\n"+string.Join("\n",items);
