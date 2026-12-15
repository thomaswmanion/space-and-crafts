using System.Reflection;
using SpaceAndCrafts.Cameras;
using UnityEditor;
using UnityEngine;
var rig = UnityEngine.Object.FindAnyObjectByType<PlatformingCameraRig>();
var pf = typeof(PlatformingCameraRig).GetField("_pitch", BindingFlags.Instance | BindingFlags.NonPublic);
var atmo = RenderSettings.skybox;
return $"scene={UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}, pitch={pf?.GetValue(rig)}, sky={AssetDatabase.GetAssetPath(atmo?.GetTexture("_MainTex"))}, exposure={(atmo != null ? atmo.GetFloat("_Exposure") : -1)}";
