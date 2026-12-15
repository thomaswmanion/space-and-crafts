using SpaceAndCrafts.Art;
using UnityEngine;

var root = GameObject.Find("Splat_TEMP");
var visual = root == null ? null : root.transform.Find("ART_MeshySplatVisual");
var repair = root == null ? null : root.GetComponent<SplatVisualRepair>();
var mode = root == null ? null : root.GetComponent<SplatMeshyVisualMode>();
var mat = Resources.Load<Material>("Characters/Mat_Splat_Catchlight_ProductionV1");
var skyTex = Resources.Load<Texture2D>("Environment/ArrivalNordicFjordSkyOnlyV3");
var skyMat = Resources.Load<Material>("Environment/ArrivalNordicFjordSkyboxV3");
$"playing={Application.isPlaying} scene={UnityEngine.SceneManagement.SceneManager.GetActiveScene().name} root={(root != null)} repair={(repair != null ? repair.enabled.ToString() : "missing")} mode={(mode != null ? mode.enabled.ToString() : "missing")} meshActive={(visual != null ? visual.gameObject.activeInHierarchy.ToString() : "missing")} catchlight={mat != null} catchShader={(mat != null ? mat.shader.name : "missing")} skyTex={skyTex != null} skySize={(skyTex != null ? $"{skyTex.width}x{skyTex.height}" : "missing")} skyMat={skyMat != null} renderSky={(RenderSettings.skybox != null ? RenderSettings.skybox.name : "null")} activeSkyTex={(RenderSettings.skybox != null && RenderSettings.skybox.GetTexture("_MainTex") != null ? RenderSettings.skybox.GetTexture("_MainTex").name : "none")}" 
