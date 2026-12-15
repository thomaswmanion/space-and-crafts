using UnityEditor;
using UnityEngine;
using SpaceAndCrafts.Art;
var p=GameObject.FindGameObjectWithTag("Player"); var vis=SplatMeshyVisualMode.ResolveVisual(p.transform); var cap=vis.GetComponentsInChildren<Transform>(true)[0]; foreach(var t in vis.GetComponentsInChildren<Transform>(true)) if(t.name=="Cap") cap=t;
var asset=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SpaceAndCrafts/Art/Characters/Splat/ReviewOnly/Iter2278_BackwardCapBill/Splat_BackwardCapBill_Candidate_Iter2278.prefab");
var go=PrefabUtility.InstantiatePrefab(asset,cap) as GameObject; go.transform.localPosition=Vector3.zero;go.transform.localRotation=Quaternion.identity;go.transform.localScale=Vector3.one;
var rs=go.GetComponentsInChildren<Renderer>(true);var mf=go.GetComponent<MeshFilter>();var cam=Camera.main;
var info=$"asset={asset!=null} go={go.name} parent={go.transform.parent?.name} pos={go.transform.position:F3} local={go.transform.localPosition:F3} mesh={mf?.sharedMesh?.name} materials={go.GetComponent<MeshRenderer>()?.sharedMaterials.Length} renderers={rs.Length} enabled={rs[0].enabled} bounds={rs[0].bounds.center:F3}/{rs[0].bounds.size:F3} cameraMask={cam.cullingMask} layer={go.layer} visible={rs[0].isVisible}";
Object.DestroyImmediate(go); return info;
