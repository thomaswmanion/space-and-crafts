using UnityEngine;
var skyTex = Resources.Load<Texture2D>("Environment/ArrivalNordicFjordSkyOnlyV4");
var skyMat = Resources.Load<Material>("Environment/ArrivalNordicFjordSkyboxV4");
$"playing={Application.isPlaying} scene={UnityEngine.SceneManagement.SceneManager.GetActiveScene().name} skyTex={skyTex != null} skySize={(skyTex != null ? $"{skyTex.width}x{skyTex.height}" : "missing")} skyMat={skyMat != null} renderSky={(RenderSettings.skybox != null ? RenderSettings.skybox.name : "null")} activeSkyTex={(RenderSettings.skybox != null && RenderSettings.skybox.GetTexture("_MainTex") != null ? RenderSettings.skybox.GetTexture("_MainTex").name : "none")}"
