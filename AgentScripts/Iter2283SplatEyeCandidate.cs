using System.Linq;
using UnityEngine;

var root = GameObject.Find("Splat_TEMP");
var visual = root == null ? null : root.transform.Find("ART_MeshySplatVisual");
if (visual == null) throw new System.Exception("The active Meshy Splat visual was not found.");
var shader = Shader.Find("Universal Render Pipeline/Unlit");
if (shader == null) throw new System.Exception("URP Unlit shader was not found.");
var catchlightMaterial = new Material(shader) { name = "TEMP_Iter2283_SplatCatchlight" };
if (catchlightMaterial.HasProperty("_BaseColor")) catchlightMaterial.SetColor("_BaseColor", Color.white);
if (catchlightMaterial.HasProperty("_Color")) catchlightMaterial.SetColor("_Color", Color.white);
foreach (var eye in visual.GetComponentsInChildren<Transform>(true).Where(t => t.name == "EyeL" || t.name == "EyeR"))
{
    eye.localScale *= 1.22f;
    var pupil = eye.Cast<Transform>().FirstOrDefault(t => t.name == $"ART_SplatPupil_{eye.name}");
    if (pupil == null) continue;
    pupil.localScale *= 1.45f;
    var glint = GameObject.CreatePrimitive(PrimitiveType.Sphere);
    glint.name = "REVIEW_Iter2283_Catchlight";
    glint.transform.SetParent(pupil, false);
    glint.transform.localPosition = new Vector3(-0.18f, 0.18f, 0.50f);
    glint.transform.localScale = Vector3.one * 0.17f;
    var collider = glint.GetComponent<Collider>();
    if (collider != null) Object.Destroy(collider);
    var renderer = glint.GetComponent<Renderer>();
    renderer.sharedMaterial = catchlightMaterial;
    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    renderer.receiveShadows = false;
}
"Applied temporary 1.22x eye bones, 1.45x pupils, and white catchlights to active Meshy Splat. Nothing saved." 
