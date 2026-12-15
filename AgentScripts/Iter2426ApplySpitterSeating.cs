using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
var scene=SceneManager.GetActiveScene();
var method=typeof(SpaceAndCrafts.EditorTools.CraftEnemiesSceneInstaller).GetMethod("SeatCraftVisualOnGround",BindingFlags.NonPublic|BindingFlags.Static);
if(method==null) return "SeatCraftVisualOnGround missing";
var rows=new System.Collections.Generic.List<string>();
foreach(var spitter in Object.FindObjectsByType<SpaceAndCrafts.AI.ScrapSpitter>()){
 var renderer=spitter.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r=>r.enabled&&r.transform!=spitter.transform);
 if(renderer==null) continue;
 var visual=renderer.transform;
 while(visual.parent!=null&&visual.parent!=spitter.transform) visual=visual.parent;
 var all=visual.GetComponentsInChildren<Renderer>(true).Where(r=>r.enabled).ToArray();
 var before=all.Min(r=>r.bounds.min.y);
 method.Invoke(null,new object[]{visual.gameObject,spitter.transform.position.y});
 all=visual.GetComponentsInChildren<Renderer>(true).Where(r=>r.enabled).ToArray();
 var after=all.Min(r=>r.bounds.min.y);
 EditorUtility.SetDirty(spitter.gameObject);
 rows.Add($"{spitter.name}: visual={visual.name} ground={spitter.transform.position.y:F3} minY {before:F3}->{after:F3} rise={after-before:F3}");
}
EditorSceneManager.MarkSceneDirty(scene);
var saved=EditorSceneManager.SaveScene(scene);
return $"saved={saved}\n"+string.Join("\n",rows);
