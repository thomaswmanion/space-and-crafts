using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
var scene=SceneManager.GetActiveScene();
var arch=GameObject.Find("World1_WorkshopCraftArch");
if(!scene.IsValid()||arch==null) return $"scene={scene.path} arch={(arch!=null)}";
var proxy=arch.GetComponent<BoxCollider>();
if(proxy==null||!proxy.isTrigger||arch.layer!=31){
 var t=typeof(SpaceAndCrafts.EditorTools.World1OpenLandBuilder);
 var m=t.GetMethod("AddCameraFadeProxy",BindingFlags.NonPublic|BindingFlags.Static);
 if(m==null) return "AddCameraFadeProxy missing";
 m.Invoke(null,new object[]{arch});
}
EditorSceneManager.MarkSceneDirty(scene);
var saved=EditorSceneManager.SaveScene(scene);
return $"saved={saved} layer={arch.layer} trigger={arch.GetComponent<BoxCollider>()?.isTrigger} bounds={arch.GetComponent<BoxCollider>()?.bounds}";
