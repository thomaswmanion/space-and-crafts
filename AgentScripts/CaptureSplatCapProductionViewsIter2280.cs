using System;
using System.IO;
using UnityEngine;
using UnityEditor;

var player = GameObject.FindGameObjectWithTag("Player");
var camera = Camera.main;
if (player == null || camera == null) return $"blocked: player={player != null}, camera={camera != null}, playing={EditorApplication.isPlaying}";
if (EditorApplication.isPlaying) return "blocked: exit Play Mode before offline camera render";

var cameraTransform = camera.transform;
var parent = cameraTransform.parent;
var savedPosition = cameraTransform.position;
var savedRotation = cameraTransform.rotation;
var savedFov = camera.fieldOfView;
var savedTarget = camera.targetTexture;
var settings = AssetDatabase.LoadAssetAtPath<SpaceAndCrafts.Cameras.CameraSettings>("Assets/SpaceAndCrafts/ScriptableObjects/CameraSettings.asset");
var distance = settings != null ? settings.Distance : 5.2f;
var height = settings != null ? settings.Height - settings.FocusHeight : 0.75f;
var fov = settings != null ? settings.FieldOfView : 56f;
var target = player.transform.position + Vector3.up * (settings != null ? settings.FocusHeight : 0.85f);
var outputDir = Path.GetFullPath("Logs/score-comparison/iter2280-splat-cap-production-views");
Directory.CreateDirectory(outputDir);
var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
var texture = new Texture2D(1280, 720, TextureFormat.RGB24, false);
var views = new[] { ("rear", -player.transform.forward), ("side", player.transform.right), ("front", player.transform.forward) };
var previousActive = RenderTexture.active;
try
{
    cameraTransform.SetParent(null, true);
    camera.targetTexture = rt;
    camera.fieldOfView = fov;
    foreach (var view in views)
    {
        cameraTransform.position = target + view.Item2 * distance + Vector3.up * height;
        cameraTransform.LookAt(target, Vector3.up);
        camera.Render();
        RenderTexture.active = rt;
        texture.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        texture.Apply(false, false);
        File.WriteAllBytes(Path.Combine(outputDir, view.Item1 + ".png"), texture.EncodeToPNG());
    }
    return $"captured rear/side/front 1280x720 at distance={distance:F2}, heightOffset={height:F2}, fov={fov:F1}; output={outputDir}; activeMode={SpaceAndCrafts.Art.SplatMeshyVisualMode.IsEnabledOn(player.transform)}";
}
finally
{
    RenderTexture.active = previousActive;
    camera.targetTexture = savedTarget;
    camera.fieldOfView = savedFov;
    cameraTransform.SetParent(parent, true);
    cameraTransform.SetPositionAndRotation(savedPosition, savedRotation);
    rt.Release();
    UnityEngine.Object.DestroyImmediate(rt);
    UnityEngine.Object.DestroyImmediate(texture);
}

