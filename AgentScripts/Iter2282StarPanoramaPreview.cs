using System.Reflection;
using System.Threading.Tasks;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.UI;
using UnityEditor;
using UnityEngine;
var rig = UnityEngine.Object.FindAnyObjectByType<PlatformingCameraRig>();
var atmo = UnityEngine.Object.FindAnyObjectByType<ArrivalStyleAtmosphere>();
var sf = typeof(PlatformingCameraRig).GetField("settings", BindingFlags.Instance | BindingFlags.NonPublic);
var pf = typeof(PlatformingCameraRig).GetField("_pitch", BindingFlags.Instance | BindingFlags.NonPublic);
if (rig != null)
{
    var s=(CameraSettings)sf.GetValue(rig); s.MinPitch=-28f;
    pf.SetValue(rig, -26f);
}
var sky=(Material)typeof(ArrivalStyleAtmosphere).GetField("_arrivalSkybox",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(atmo);
var tex=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SpaceAndCrafts/Art/Environment/RainbowKingdom/ReviewOnly/ArrivalNordicFjordPanoramaStarsCandidate_Iter2282.png");
sky.SetTexture("_MainTex",tex); sky.SetFloat("_Exposure",1.08f);
await Task.Delay(500);
return $"pitch={pf?.GetValue(rig)}, min={((CameraSettings)sf.GetValue(rig)).MinPitch}, sky={sky.GetTexture("_MainTex").name}";




