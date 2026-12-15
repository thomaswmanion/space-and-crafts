using UnityEditor;
using UnityEngine;
return new { skyboxName = RenderSettings.skybox != null ? RenderSettings.skybox.name : "none", skyboxPath = RenderSettings.skybox != null ? AssetDatabase.GetAssetPath(RenderSettings.skybox) : "" };
