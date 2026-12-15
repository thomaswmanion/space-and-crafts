using UnityEditor;
using UnityEngine;
var mesh=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/SpaceAndCrafts/Art/Characters/Splat/OdysseyHero/Splat_BackwardCapBill_Iter2280.asset");
var mats=new[]{AssetDatabase.LoadAssetAtPath<Material>("Assets/SpaceAndCrafts/Art/Characters/Splat/OdysseyHero/Materials/Mat_Splat_Cap.mat"),AssetDatabase.LoadAssetAtPath<Material>("Assets/SpaceAndCrafts/Art/Characters/Splat/OdysseyHero/Materials/Mat_Splat_CapStrap.mat"),AssetDatabase.LoadAssetAtPath<Material>("Assets/SpaceAndCrafts/Art/Characters/Splat/OdysseyHero/Materials/Mat_Splat_CapStrap.mat")};
var root=new GameObject(SpaceAndCrafts.EditorTools.SplatBackwardCapBillProduction.BillObjectName);
try{
 var filter=root.AddComponent<MeshFilter>();filter.sharedMesh=mesh;
 var renderer=root.AddComponent<MeshRenderer>();renderer.sharedMaterials=mats;
 var saved=PrefabUtility.SaveAsPrefabAsset(root,SpaceAndCrafts.EditorTools.SplatBackwardCapBillProduction.ProductionPrefabPath);
 AssetDatabase.SaveAssets();
 return $"saved={(saved!=null)} filter={root.GetComponent<MeshFilter>()!=null} mesh={mesh.vertexCount}";
}finally{Object.DestroyImmediate(root);}
