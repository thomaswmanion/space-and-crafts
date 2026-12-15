using SpaceAndCrafts.Cameras;
using UnityEngine;

var root = GameObject.Find("Splat_TEMP");
var cam = Camera.main;
if (root == null || cam == null) throw new System.Exception("Splat or gameplay camera was not found.");
var rig = UnityEngine.Object.FindAnyObjectByType<PlatformingCameraRig>();
if (rig != null) rig.enabled = false;
var target = root.transform.position + Vector3.up * 0.56f;
cam.transform.position = target + Vector3.forward * 5.45f;
cam.transform.LookAt(target, Vector3.up);
$"front review camera={cam.name} distance={Vector3.Distance(cam.transform.position,target):F2} fov={cam.fieldOfView:F1} rigDisabled={rig != null}" 
