using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using SpaceAndCrafts.Art;

const string reviewFolder = "Assets/SpaceAndCrafts/Art/Characters/Splat/ReviewOnly/Iter2280_BackwardCapBill";
const string meshPath = reviewFolder + "/Splat_BackwardCapBill_Candidate_Iter2280.asset";
const string prefabPath = reviewFolder + "/Splat_BackwardCapBill_Candidate_Iter2280.prefab";
if (EditorApplication.isPlaying) return "blocked: stop Play Mode to keep capture and scene state isolated";
if (!AssetDatabase.IsValidFolder(reviewFolder))
{
    var parent = "Assets/SpaceAndCrafts/Art/Characters/Splat/ReviewOnly";
    if (!AssetDatabase.IsValidFolder(parent)) return "blocked: expected ReviewOnly folder missing";
    AssetDatabase.CreateFolder(parent, "Iter2280_BackwardCapBill");
}

var topMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/SpaceAndCrafts/Art/Characters/Splat/OdysseyHero/Materials/Mat_Splat_Cap.mat");
var undersideMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/SpaceAndCrafts/Art/Characters/Splat/OdysseyHero/Materials/Mat_Splat_CapStrap.mat");
if (topMaterial == null || undersideMaterial == null) return "blocked: production cap materials unavailable";

var mesh = new Mesh { name = "Splat_BackwardCapBill_Candidate_Iter2280" };
mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
const int rows = 6;
const int columns = 11;
var vertices = new List<Vector3>(rows * columns * 2);
var topTriangles = new List<int>(rows * columns * 6);
var undersideTriangles = new List<int>(rows * columns * 6);
var edgeTriangles = new List<int>(columns * 12);
for (var surface = 0; surface < 2; surface++)
{
    for (var row = 0; row < rows; row++)
    {
        var t = row / (float)(rows - 1);
        for (var column = 0; column < columns; column++)
        {
            var u = column / (float)(columns - 1) * 2f - 1f;
            // A crescent shaped, swept bill grows from a narrow stitched root,
            // widens over the back crown, then curls its wings back toward the cap.
            var width = Mathf.Lerp(0.205f, 0.485f, t) * (1f - 0.12f * u * u);
            var rootZ = -0.255f;
            var rearZ = -0.815f + 0.205f * u * u;
            var z = Mathf.Lerp(rootZ, rearZ, t) + 0.026f * Mathf.Sin(t * Mathf.PI) * (1f - u * u);
            var centerDrop = Mathf.Lerp(-0.128f, -0.194f, t);
            var wingCurl = 0.072f * u * u * t;
            var y = centerDrop + wingCurl + 0.026f * (1f - u * u) * Mathf.Sin(t * Mathf.PI);
            if (surface == 1) y -= 0.022f;
            vertices.Add(new Vector3(u * width, y, z));
        }
    }
}
var surfaceVertexCount = rows * columns;
for (var row = 0; row < rows - 1; row++)
{
    for (var column = 0; column < columns - 1; column++)
    {
        var a = row * columns + column;
        var b = a + 1;
        var c = a + columns;
        var d = c + 1;
        // Upper sheet faces outward and upward; lower sheet faces downward.
        topTriangles.Add(a); topTriangles.Add(b); topTriangles.Add(c);
        topTriangles.Add(b); topTriangles.Add(d); topTriangles.Add(c);
        var ba = a + surfaceVertexCount;
        var bb = b + surfaceVertexCount;
        var bc = c + surfaceVertexCount;
        var bd = d + surfaceVertexCount;
        undersideTriangles.Add(ba); undersideTriangles.Add(bc); undersideTriangles.Add(bb);
        undersideTriangles.Add(bb); undersideTriangles.Add(bc); undersideTriangles.Add(bd);
    }
}
void AddEdge(int topA, int topB, int bottomA, int bottomB)
{
    edgeTriangles.Add(topA); edgeTriangles.Add(topB); edgeTriangles.Add(bottomA);
    edgeTriangles.Add(topB); edgeTriangles.Add(bottomB); edgeTriangles.Add(bottomA);
}
for (var i = 0; i < columns - 1; i++)
{
    AddEdge(i, i + 1, i + surfaceVertexCount, i + 1 + surfaceVertexCount);
    var rearA = (rows - 1) * columns + i;
    var rearB = rearA + 1;
    AddEdge(rearB, rearA, rearB + surfaceVertexCount, rearA + surfaceVertexCount);
}
for (var i = 0; i < rows - 1; i++)
{
    var leftA = i * columns;
    var leftB = (i + 1) * columns;
    AddEdge(leftB, leftA, leftB + surfaceVertexCount, leftA + surfaceVertexCount);
    var rightA = i * columns + columns - 1;
    var rightB = (i + 1) * columns + columns - 1;
    AddEdge(rightA, rightB, rightA + surfaceVertexCount, rightB + surfaceVertexCount);
}
mesh.SetVertices(vertices);
mesh.subMeshCount = 3;
mesh.SetTriangles(topTriangles, 0, true);
mesh.SetTriangles(undersideTriangles, 1, true);
mesh.SetTriangles(edgeTriangles, 2, true);
mesh.RecalculateNormals();
mesh.RecalculateBounds();

var oldMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
if (oldMesh != null) AssetDatabase.DeleteAsset(meshPath);
AssetDatabase.CreateAsset(mesh, meshPath);
AssetDatabase.SaveAssets();
AssetDatabase.Refresh();
var savedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
if (savedMesh == null) return "error: ReviewOnly mesh asset did not reload";
var candidateRoot = new GameObject("Splat_BackwardCapBill_Candidate_Iter2280");
var filter = candidateRoot.AddComponent<MeshFilter>();
filter.sharedMesh = savedMesh;
var renderer = candidateRoot.AddComponent<MeshRenderer>();
renderer.sharedMaterials = new[] { topMaterial, undersideMaterial, undersideMaterial };
var savedPrefab = PrefabUtility.SaveAsPrefabAsset(candidateRoot, prefabPath);
UnityEngine.Object.DestroyImmediate(candidateRoot);
if (savedPrefab == null) return "error: ReviewOnly prefab failed to save";
AssetDatabase.SaveAssets();
AssetDatabase.Refresh();

var player = GameObject.FindGameObjectWithTag("Player");
var camera = Camera.main;
if (player == null || camera == null) return "blocked: Arrival Player/MainCamera unavailable after creating ReviewOnly assets";
var cap = SplatMeshyVisualMode.ResolveVisual(player.transform).GetComponentsInChildren<Transform>(true);
Transform capBone = null;
foreach (var item in cap) if (item.name == "Cap") { capBone = item; break; }
if (capBone == null) return "blocked: Cap bone missing; candidate assets were saved ReviewOnly only";
var view = PrefabUtility.InstantiatePrefab(savedPrefab, capBone) as GameObject;
if (view == null) return "error: could not instantiate ReviewOnly bill prefab";
view.GetComponent<MeshFilter>().sharedMesh = savedMesh;
view.transform.localPosition = Vector3.zero;
view.transform.localRotation = Quaternion.identity;
view.transform.localScale = Vector3.one;

var cameraTransform = camera.transform;
var savedParent = cameraTransform.parent;
var savedPosition = cameraTransform.position;
var savedRotation = cameraTransform.rotation;
var savedFov = camera.fieldOfView;
var savedTarget = camera.targetTexture;
var settings = AssetDatabase.LoadAssetAtPath<SpaceAndCrafts.Cameras.CameraSettings>("Assets/SpaceAndCrafts/ScriptableObjects/CameraSettings.asset");
var distance = settings != null ? settings.Distance : 5.2f;
var height = settings != null ? settings.Height - settings.FocusHeight : 0.75f;
var fov = settings != null ? settings.FieldOfView : 56f;
var target = player.transform.position + Vector3.up * (settings != null ? settings.FocusHeight : 0.85f);
var output = Path.GetFullPath("Logs/score-comparison/iter2280-splat-cap-candidate");
Directory.CreateDirectory(output);
var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
var texture = new Texture2D(1280, 720, TextureFormat.RGB24, false);
var previousActive = RenderTexture.active;
try
{
    cameraTransform.SetParent(null, true);
    camera.targetTexture = rt;
    camera.fieldOfView = fov;
    var views = new[] { ("rear", -player.transform.forward), ("side", player.transform.right), ("front", player.transform.forward) };
    foreach (var viewAngle in views)
    {
        cameraTransform.position = target + viewAngle.Item2 * distance + Vector3.up * height;
        cameraTransform.LookAt(target, Vector3.up);
        camera.Render();
        RenderTexture.active = rt;
        texture.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        texture.Apply(false, false);
        File.WriteAllBytes(Path.Combine(output, viewAngle.Item1 + ".png"), texture.EncodeToPNG());
    }
    return $"candidate captured rear/side/front at distance={distance:F2}, heightOffset={height:F2}, fov={fov:F1}; prefab={prefabPath}; mesh={meshPath}; output={output}; capBoneLocalBounds=({mesh.bounds.center:F2}/{mesh.bounds.size:F2})";
}
finally
{
    RenderTexture.active = previousActive;
    camera.targetTexture = savedTarget;
    camera.fieldOfView = savedFov;
    cameraTransform.SetParent(savedParent, true);
    cameraTransform.SetPositionAndRotation(savedPosition, savedRotation);
    if (view != null) UnityEngine.Object.DestroyImmediate(view);
    rt.Release(); UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(texture);
}

