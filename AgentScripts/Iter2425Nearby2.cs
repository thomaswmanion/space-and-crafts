using System.Linq;using UnityEngine;
var q=new Vector3(-3f,.25f,24f);var cs=Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude).Where(c=>c&&new Vector2(c.bounds.center.x-q.x,c.bounds.center.z-q.z).magnitude<3).OrderBy(c=>new Vector2(c.bounds.center.x-q.x,c.bounds.center.z-q.z).magnitude).ToArray();
return string.Join("\n",cs.Select(c=>$"{c.name} {(c.isTrigger?"trigger":"solid")} @{c.bounds.center} d={new Vector2(c.bounds.center.x-q.x,c.bounds.center.z-q.z).magnitude:F1} kind={string.Join(",",c.GetComponents<MonoBehaviour>().Where(m=>m).Select(m=>m.GetType().Name))}"));
