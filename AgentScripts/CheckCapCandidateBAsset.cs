using UnityEditor;
using UnityEngine;
var mesh=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/SpaceAndCrafts/Art/Characters/Splat/ReviewOnly/Iter2280_BackwardCapBill/Splat_BackwardCapBill_Candidate_Iter2280.asset");
var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SpaceAndCrafts/Art/Characters/Splat/ReviewOnly/Iter2280_BackwardCapBill/Splat_BackwardCapBill_Candidate_Iter2280.prefab");
var mf=prefab?.GetComponent<MeshFilter>();
var go=PrefabUtility.InstantiatePrefab(prefab) as GameObject;
var instanceMesh=go?.GetComponent<MeshFilter>()?.sharedMesh;
var renderer=go?.GetComponent<MeshRenderer>();
var result=$"meshAsset={(mesh!=null?mesh.name:"null")} vertices={(mesh!=null?mesh.vertexCount:0)} assetBounds={(mesh!=null?mesh.bounds.ToString():"none")} prefabMesh={(mf?.sharedMesh!=null?mf.sharedMesh.name:"null")} instanceMesh={(instanceMesh!=null?instanceMesh.name:"null")} instanceBounds={(renderer!=null?renderer.bounds.size.ToString():"none")}";
if(go!=null) Object.DestroyImmediate(go);
return result;

