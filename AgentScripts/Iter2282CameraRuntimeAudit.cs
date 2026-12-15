using System.Reflection;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Player;
using UnityEngine;
var r=UnityEngine.Object.FindAnyObjectByType<PlatformingCameraRig>();
var i=UnityEngine.Object.FindAnyObjectByType<SplatInputReader>();
string V(string n)=>typeof(PlatformingCameraRig).GetField(n,BindingFlags.Instance|BindingFlags.NonPublic)?.GetValue(r)?.ToString()??"null";
var c=Camera.main;
return $"pitch={V("_pitch")} guide={V("_guidePitch")} until={V("_guideUntil")} yaw={V("_yaw")} input={i?.Look} camPos={c?.transform.position} camRot={c?.transform.eulerAngles} camForward={c?.transform.forward} player={r?.FocusPointForDiagnostics} time={Time.time}";
