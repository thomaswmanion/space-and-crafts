using System.Linq;
using UnityEngine;
using SpaceAndCrafts.Art;
var player=GameObject.FindGameObjectWithTag("Player"); var visual=SplatMeshyVisualMode.ResolveVisual(player.transform);
var cap=visual.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="Cap");
var skin=visual.GetComponentInChildren<SkinnedMeshRenderer>(true); var baked=new Mesh(); skin.BakeMesh(baked);
var result=$"cap local={cap.localPosition:F3} lossy={cap.lossyScale:F3}, mesh={skin.sharedMesh.name}, submeshes={skin.sharedMesh.subMeshCount}\n";
for(int s=0;s<skin.sharedMesh.subMeshCount;s++){var sm=skin.sharedMesh.GetSubMesh(s);var inds=skin.sharedMesh.GetIndices(s);var b=new Bounds();var init=false; foreach(var i in inds){var w=skin.transform.TransformPoint(baked.vertices[i]); var q=cap.InverseTransformPoint(w); if(!init){b=new Bounds(q,Vector3.zero);init=true;}else b.Encapsulate(q);} result += $"sub={s} mat={(s<skin.sharedMaterials.Length?skin.sharedMaterials[s]?.name:"none")} verts={inds.Length} capLocalBounds={b.center:F3}/{b.size:F3}\n";}
return result;
