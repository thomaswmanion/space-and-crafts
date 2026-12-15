using UnityEditor;
using UnityEngine;
var path=SpaceAndCrafts.EditorTools.SplatBackwardCapBillProduction.ProductionPrefabPath;
var a=AssetDatabase.LoadAssetAtPath<GameObject>(path);
var status=$"asset={(a!=null)} pathAsset={(a!=null?a.name:"none")} exists={System.IO.File.Exists(path)} source={(a!=null?PrefabUtility.GetPrefabAssetType(a).ToString():"none")}";
if(a!=null){var ps=PrefabUtility.LoadPrefabContents(path);status+=$" loaded={ps!=null} filter={(ps!=null&&ps.GetComponent<MeshFilter>()!=null)} components={(ps!=null?ps.GetComponents<Component>().Length.ToString():"none")}";if(ps!=null)PrefabUtility.UnloadPrefabContents(ps);}
return status;

