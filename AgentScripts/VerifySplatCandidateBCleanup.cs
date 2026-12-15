var scene=UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
var candidate=UnityEngine.GameObject.Find("~ReviewOnly_CandidateB_Runtime");
return $"scene={scene.path} valid={scene.IsValid()} loaded={scene.isLoaded} candidate={(candidate!=null)} playing={UnityEditor.EditorApplication.isPlaying}";
