using System.Linq;
using UnityEngine;
var fade=Object.FindObjectsByType<SpaceAndCrafts.Cameras.CameraCollision>().FirstOrDefault();
var arch=GameObject.Find("World1_WorkshopCraftArch");
var rs=arch!=null?arch.GetComponentsInChildren<Renderer>(true):System.Array.Empty<Renderer>();
return $"hidden={fade?.HiddenOccluderCountForDiagnostics} archLayer={arch?.layer} proxy={arch?.GetComponent<BoxCollider>()?.isTrigger} archRendererOff={string.Join(",",rs.Select(r=>$"{r.name}:{r.forceRenderingOff}"))}";
