using System.Reflection;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Player;
using UnityEngine;
var r = UnityEngine.Object.FindAnyObjectByType<PlatformingCameraRig>();
var i = UnityEngine.Object.FindAnyObjectByType<SplatInputReader>();
var p=typeof(PlatformingCameraRig).GetField("_pitch",BindingFlags.Instance|BindingFlags.NonPublic);
return $"pitch={p?.GetValue(r)}, look={i?.Look}, mouse={i?.LookIsMouseDelta}, pad={i?.LookIsGamepadStick}";
