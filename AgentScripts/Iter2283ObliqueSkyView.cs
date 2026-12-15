using UnityEngine;
var camera = Camera.main;
var splat = GameObject.Find("Splat_TEMP");
if (camera == null || splat == null) throw new System.Exception("Camera or Splat_TEMP missing");
var rigs = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
var disabledRig = "none";
foreach (var component in rigs) { if (component != null && component.GetType().Name.Contains("PlatformingCameraRig")) { component.enabled = false; disabledRig = component.GetType().Name; } }
var target = splat.transform.position + Vector3.up * 0.55f;
var offset = camera.transform.position - target;
camera.transform.position = target + Quaternion.Euler(0f, -42f, 0f) * offset;
camera.transform.LookAt(target);
$"camera={camera.name} yaw={camera.transform.eulerAngles.y:F1} rigDisabled={disabledRig}"
