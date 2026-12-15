using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.EditorTools;
const string scenePath = "Assets/SpaceAndCrafts/Scenes/RainbowWorld/RainbowWorld_Arrival.unity";
const string prefabPath = "Assets/SpaceAndCrafts/Prefabs/Characters/Splat_TEMP.prefab";
var report = "";
var prefab = PrefabUtility.LoadPrefabContents(prefabPath);
try
{
    var visual = SplatMeshyVisualMode.ResolveVisual(prefab.transform);
    Transform cap = null;
    Transform bill = null;
    var count = 0;
    foreach (var t in visual.GetComponentsInChildren<Transform>(true))
    {
        if (t.name == "Cap") cap = t;
        if (t.name == SplatBackwardCapBillProduction.BillObjectName) { count++; bill = t; }
    }
    var cc = prefab.GetComponent<CharacterController>();
    var colliders = prefab.GetComponentsInChildren<Collider>(true).Length;
    report = $"prefab mode={SplatMeshyVisualMode.IsEnabledOn(prefab.transform)} visual={visual.name} Cap={(cap != null)} billCount={count} billParent={(bill != null ? bill.parent.name : "missing")} mesh={(bill != null ? bill.GetComponent<MeshFilter>()?.sharedMesh?.name : "missing")} meshBounds={(bill != null ? bill.GetComponent<MeshFilter>().sharedMesh.bounds.size.ToString() : "missing")} rendererBounds={(bill != null ? bill.GetComponent<Renderer>().bounds.size.ToString() : "missing")} controller={(cc != null ? cc.height : 0):F3}/{(cc != null ? cc.radius : 0):F3} colliders={colliders}";
}
finally { PrefabUtility.UnloadPrefabContents(prefab); }
var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
var player = GameObject.Find("Splat_TEMP");
var sceneVisual = SplatMeshyVisualMode.ResolveVisual(player.transform);
Transform sceneBill = null;
foreach (var t in sceneVisual.GetComponentsInChildren<Transform>(true)) if (t.name == SplatBackwardCapBillProduction.BillObjectName) sceneBill = t;
report += $"\nscene path={scene.path} dirty={scene.isDirty} visual={sceneVisual.name} bill={(sceneBill != null)} parent={(sceneBill != null ? sceneBill.parent.name : "missing")} colliders={player.GetComponentsInChildren<Collider>(true).Length} controller={player.GetComponent<CharacterController>().height:F3}/{player.GetComponent<CharacterController>().radius:F3}";
return report;
