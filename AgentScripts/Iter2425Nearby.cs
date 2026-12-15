using System.Linq;
using UnityEngine;
var p=new Vector3(-3.8f,0.25f,30f);
var result=Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude).Where(c=>c!=null && (new Vector2(c.bounds.center.x-p.x,c.bounds.center.z-p.z)).magnitude<3.5f).OrderBy(c=>(new Vector2(c.bounds.center.x-p.x,c.bounds.center.z-p.z)).magnitude).Select(c=>$"{c.name} {(c.isTrigger?"trigger":"solid")} d={new Vector2(c.bounds.center.x-p.x,c.bounds.center.z-p.z).magnitude:F1} bounds={c.bounds}");
return string.Join("\n",result);
