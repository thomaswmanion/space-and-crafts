using System.Linq;
using System.Reflection;
using UnityEngine;
string P(Transform t){var s=t.name;while(t.parent!=null){t=t.parent;s=t.name+"/"+s;}return s;}
var cams=Object.FindObjectsByType<Camera>().Where(c=>c.enabled&&c.gameObject.activeInHierarchy).Select(c=>$"cam {P(c.transform)} main={c.CompareTag("MainCamera")} pos={c.transform.position} yaw={c.transform.eulerAngles.y:F1}");
var players=Object.FindObjectsByType<SpaceAndCrafts.Player.SplatMotor>().Select(p=>$"player {P(p.transform)} active={p.gameObject.activeInHierarchy} enabled={p.enabled} pos={p.transform.position} cameraPoint={Camera.main.WorldToViewportPoint(p.transform.position)}");
var rigs=Object.FindObjectsByType<SpaceAndCrafts.Cameras.PlatformingCameraRig>().Select(r=>{
 var target=typeof(SpaceAndCrafts.Cameras.PlatformingCameraRig).GetField("followTarget",BindingFlags.Instance|BindingFlags.NonPublic)?.GetValue(r) as Transform;
 return $"rig={P(r.transform)} target={(target!=null?P(target):"null")}";
});
return string.Join("\n",cams.Concat(players).Concat(rigs));
