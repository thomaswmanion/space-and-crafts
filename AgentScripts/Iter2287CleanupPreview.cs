using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
var previews = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt)
    .Where(scene => scene.IsValid() && scene.isLoaded && scene.GetRootGameObjects().Any(root => root.name == "RouteReviewPresenter" || root.name == "RouteReviewCamera"))
    .ToArray();
var madeMaterials = Resources.FindObjectsOfTypeAll<Material>().Where(x => x != null && (x.name.StartsWith("Mat_AwakenedRainbowRoute_") || x.name.StartsWith("Mat_RainbowRouteStar_"))).ToArray();
var madeMeshes = Resources.FindObjectsOfTypeAll<Mesh>().Where(x => x != null && x.name == "Mesh_AwakenedRainbowRouteStars").ToArray();
foreach (var material in madeMaterials) Object.DestroyImmediate(material);
foreach (var mesh in madeMeshes) Object.DestroyImmediate(mesh);
var closed = 0;
foreach (var scene in previews) if (EditorSceneManager.CloseScene(scene, true)) closed++;
var home = SceneManager.GetSceneByPath("Assets/SpaceAndCrafts/Scenes/Menus/HomeMenu.unity");
var arrival = SceneManager.GetSceneByPath("Assets/SpaceAndCrafts/Scenes/RainbowWorld/RainbowWorld_Arrival.unity");
if (arrival.IsValid() && arrival.isLoaded) EditorSceneManager.SetActiveScene(arrival);
else if (home.IsValid() && home.isLoaded) EditorSceneManager.SetActiveScene(home);
return new { closedPreviewScenes = closed, materialsReleased = madeMaterials.Length, meshesReleased = madeMeshes.Length, remainingUserSceneDirty = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Where(scene => scene.isLoaded).Any(scene => scene.isDirty), activeScene = SceneManager.GetActiveScene().path };
