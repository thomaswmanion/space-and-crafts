using System.Reflection;
using SpaceAndCrafts.Cameras;
using UnityEngine;
var rig = UnityEngine.Object.FindAnyObjectByType<PlatformingCameraRig>();
var pitch = typeof(PlatformingCameraRig).GetField("_pitch", BindingFlags.Instance | BindingFlags.NonPublic);
var settings = (CameraSettings)typeof(PlatformingCameraRig).GetField("settings", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(rig);
return $"pitch={pitch?.GetValue(rig)}, min={settings.MinPitch}, max={settings.MaxPitch}, camPos={rig.GetComponentInChildren<Camera>().transform.position}";
