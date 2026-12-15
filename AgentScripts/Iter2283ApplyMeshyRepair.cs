using System.Linq;
using SpaceAndCrafts.Art;
using UnityEngine;

var root = GameObject.Find("Splat_TEMP");
if (root == null) throw new System.Exception("Splat root is missing.");
SplatVisualRepair.Repair(root.transform);
var visual = root.transform.Find("ART_MeshySplatVisual");
var eyes = visual == null ? "missing visual" : string.Join(" | ", new[] { "EyeL", "EyeR" }.Select(eyeName =>
{
    Transform eye = null;
    foreach (var t in visual.GetComponentsInChildren<Transform>(true)) if (t.name == eyeName) { eye = t; break; }
    if (eye == null) return $"{eyeName}=missing";
    Transform pupil = null;
    for (var i = 0; i < eye.childCount; i++) if (eye.GetChild(i).name == $"ART_SplatPupil_{eye.name}") pupil = eye.GetChild(i);
    var glintCount = pupil == null ? 0 : pupil.childCount;
    return $"{eyeName} eye={eye.localScale} pupil={(pupil != null ? pupil.localScale.ToString() : "missing")} glints={glintCount}";
}));
var skyMat = Resources.Load<Material>("Environment/ArrivalNordicFjordSkyboxV3");
if (skyMat == null) throw new System.Exception("Sky-only V3 material is missing from Resources.");
RenderSettings.skybox = new Material(skyMat) { name = "TEMP_Iter2283_SkyOnlyV3Preview" };
var mainCam = Camera.main;
if (mainCam != null) mainCam.clearFlags = CameraClearFlags.Skybox;
$"Runtime repair applied; eyes: {eyes}; assigned sky texture={RenderSettings.skybox.GetTexture("_MainTex").name}" 
