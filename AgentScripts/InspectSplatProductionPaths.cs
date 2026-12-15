using UnityEditor;
using UnityEngine;
var paths=new[]{"Assets/SpaceAndCrafts/Prefabs/Characters/Splat_TEMP.prefab","Assets/SpaceAndCrafts/Art/Characters/Splat/OdysseyHero/Splat_Hero_Odyssey.fbx"};
var report="";
foreach(var path in paths){
 var root=path.EndsWith(".prefab")?PrefabUtility.LoadPrefabContents(path):AssetDatabase.LoadAssetAtPath<GameObject>(path);
 report += "\n"+path+" root="+(root!=null?root.name:"null");
 if(root!=null){
  foreach(var t in root.GetComponentsInChildren<Transform>(true)) if(t.name=="Cap"||t.name=="ART_MeshySplatVisual"||t.name=="ART_SplatVisual") report += $"\n {t.name} path={GetPath(t,root.transform)} localPos={t.localPosition} localScale={t.localScale}";
  if(path.EndsWith(".prefab")) PrefabUtility.UnloadPrefabContents(root);
 }
}
return report;
string GetPath(Transform t,Transform r){var s=t.name;while(t.parent!=null&&t.parent!=r){t=t.parent;s=t.name+"/"+s;}return s;}
