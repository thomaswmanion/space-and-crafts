using System.Linq;
using System.Reflection;
using SpaceAndCrafts.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
var presenter=Object.FindAnyObjectByType<GatewayRevealPresenter>();
var routeRoot=presenter!=null?presenter.transform.Find("ART_AwakenedRainbowRoutes"):null;
var materials=Resources.FindObjectsOfTypeAll<Material>().Where(x=>x!=null&&(x.name.StartsWith("Mat_AwakenedRainbowRoute_")||x.name.StartsWith("Mat_RainbowRouteStar_"))).ToArray();
var meshes=Resources.FindObjectsOfTypeAll<Mesh>().Where(x=>x!=null&&x.name=="Mesh_AwakenedRainbowRouteStars").ToArray();
foreach(var material in materials) Object.DestroyImmediate(material);
foreach(var mesh in meshes) Object.DestroyImmediate(mesh);
if(routeRoot!=null) Object.DestroyImmediate(routeRoot.gameObject);
var cameraObject=GameObject.Find("ArrivalRoutesReviewCamera");
if(cameraObject!=null) Object.DestroyImmediate(cameraObject);
if(presenter!=null){ typeof(GatewayRevealPresenter).GetField("_rainbowRouteRails",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(presenter).GetType().GetMethod("Clear").Invoke(typeof(GatewayRevealPresenter).GetField("_rainbowRouteRails",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(presenter),null); typeof(GatewayRevealPresenter).GetField("_rainbowRouteRoot",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(presenter,null); typeof(GatewayRevealPresenter).GetField("_rainbowRouteRailMaterials",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(presenter,null); typeof(GatewayRevealPresenter).GetField("_rainbowRouteStarMaterials",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(presenter,null); typeof(GatewayRevealPresenter).GetField("_rainbowRouteStarMesh",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(presenter,null); }
RenderSettings.skybox=AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
return new{removedRoot=routeRoot!=null,removedCamera=cameraObject!=null,materials=materials.Length,meshes=meshes.Length,skybox=RenderSettings.skybox!=null?RenderSettings.skybox.name:"none"};
