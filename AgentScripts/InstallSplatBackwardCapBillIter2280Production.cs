using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.EditorTools;
const string playerPrefabPath="Assets/SpaceAndCrafts/Prefabs/Characters/Splat_TEMP.prefab";
const string arrivalPath="Assets/SpaceAndCrafts/Scenes/RainbowWorld/RainbowWorld_Arrival.unity";
if(EditorApplication.isPlaying)return "blocked: Editor is in Play Mode";
var scene=EditorSceneManager.GetActiveScene();
if(scene.path!=arrivalPath||!scene.isLoaded)return "blocked: Arrival must be active; active="+scene.path;
if(scene.isDirty)return "blocked: Arrival scene already has unsaved edits";
var backupDir=Path.GetFullPath("Logs/score-comparison/iter2280-production-cap-install");
Directory.CreateDirectory(backupDir);
var prefabBackup=Path.Combine(backupDir,"Splat_TEMP.prefab.before");
var sceneBackup=Path.Combine(backupDir,"RainbowWorld_Arrival.unity.before");
if(File.Exists(prefabBackup)!=File.Exists(sceneBackup))return "blocked: only one pre-install snapshot exists";
if(!File.Exists(prefabBackup))File.Copy(playerPrefabPath,prefabBackup,false);
if(!File.Exists(sceneBackup))File.Copy(arrivalPath,sceneBackup,false);
SplatBackwardCapBillProduction.EnsureProductionAssets();
var prefabRoot=PrefabUtility.LoadPrefabContents(playerPrefabPath);
if(prefabRoot==null)return "error: could not load player prefab";
string prefabReport;
try{
 var cc=prefabRoot.GetComponent<CharacterController>();
 var beforeColliderCount=prefabRoot.GetComponentsInChildren<Collider>(true).Length;
 var visual=SplatMeshyVisualMode.ResolveVisual(prefabRoot.transform);
 if(visual==null)throw new System.InvalidOperationException("Reusable prefab Meshy visual missing");
 SplatBackwardCapBillProduction.AttachToMeshyVisual(visual);
 var bill=visual.Find("Armature/Root/Body/Cap/ART_SplatBackwardCapBill");
 if(bill==null)throw new System.InvalidOperationException("Bill did not attach under prefab Cap bone");
 if(cc==null||beforeColliderCount!=prefabRoot.GetComponentsInChildren<Collider>(true).Length)throw new System.InvalidOperationException("Player collider hierarchy changed");
 if(PrefabUtility.SaveAsPrefabAsset(prefabRoot,playerPrefabPath)==null)throw new System.InvalidOperationException("Player prefab save failed");
 prefabReport=$"prefab={playerPrefabPath} visual={visual.name} bill={bill.name} colliders={beforeColliderCount} controllerHeight={cc.height:F3} meshBounds={bill.GetComponent<Renderer>().bounds.size}";
}finally{PrefabUtility.UnloadPrefabContents(prefabRoot);}
var splat=GameObject.Find("Splat_TEMP");
if(splat==null)return "error: Splat_TEMP missing in Arrival";
var sceneVisual=SplatMeshyVisualMode.ResolveVisual(splat.transform);
if(sceneVisual==null)return "error: Arrival Meshy visual missing";
var sceneColliderCount=splat.GetComponentsInChildren<Collider>(true).Length;
var sceneController=splat.GetComponent<CharacterController>();
SplatBackwardCapBillProduction.AttachToMeshyVisual(sceneVisual);
var sceneBill=sceneVisual.Find("Armature/Root/Body/Cap/ART_SplatBackwardCapBill");
if(sceneBill==null)return "error: bill did not attach under Arrival Cap bone";
if(sceneController==null||sceneColliderCount!=splat.GetComponentsInChildren<Collider>(true).Length)return "error: Arrival collision hierarchy changed";
EditorSceneManager.MarkSceneDirty(scene);
if(!EditorSceneManager.SaveScene(scene))return "error: Arrival scene save failed";
AssetDatabase.SaveAssets();
return prefabReport+$"; scene={arrivalPath} bill={sceneBill.name} colliders={sceneColliderCount} controllerHeight={sceneController.height:F3} bounds={sceneBill.GetComponent<Renderer>().bounds.size}; backup={backupDir}";




