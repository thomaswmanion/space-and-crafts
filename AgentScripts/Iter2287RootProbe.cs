using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
var scene=SceneManager.GetActiveScene();
return new { path=scene.path, roots=scene.GetRootGameObjects().Select(g=>g.name).ToArray(), reviewCamera=GameObject.Find("ArrivalRoutesReviewCamera")!=null, routeRoot=GameObject.Find("ART_AwakenedRainbowRoutes")!=null, sky=RenderSettings.skybox!=null?RenderSettings.skybox.name:"none" };
