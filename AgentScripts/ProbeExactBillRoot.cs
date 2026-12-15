using UnityEditor;
using UnityEngine;
var mesh=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/SpaceAndCrafts/Art/Characters/Splat/OdysseyHero/Splat_BackwardCapBill_Iter2280.asset");
var root=new GameObject("ART_SplatBackwardCapBill");
var pre=root.GetComponent<MeshFilter>();
var filter=pre;
if(filter==null)filter=root.AddComponent<MeshFilter>();
var check=root.GetComponent<MeshFilter>();
var result=$"preNull={pre==null} filterNull={filter==null} checkNull={check==null} components={root.GetComponents<Component>().Length} mesh={(mesh!=null?mesh.vertexCount:0)}";
filter.sharedMesh=mesh;
result+=$" assigned={(filter.sharedMesh!=null)}";
Object.DestroyImmediate(root);
return result;

