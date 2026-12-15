using System.Linq;
using UnityEngine;

var root = GameObject.Find("Splat_TEMP");
var visual = root == null ? null : root.transform.Find("ART_MeshySplatVisual");
var face = visual == null ? null : visual.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "FaceRoot");
var eyes = face == null ? "no face" : string.Join(" | ", face.GetComponentsInChildren<Transform>(true).Where(t => t.name == "EyeL" || t.name == "EyeR").Select(t => $"{t.name} wpos={t.position} wrot={t.rotation.eulerAngles} up={t.up} fwd={t.forward} local={t.localPosition}"));
$"playing={Application.isPlaying} rootpos={(root != null ? root.transform.position.ToString() : "missing")} rootfwd={(root != null ? root.transform.forward.ToString() : "missing")} visualfwd={(visual != null ? visual.forward.ToString() : "missing")} visualrot={(visual != null ? visual.rotation.eulerAngles.ToString() : "missing")} facefwd={(face != null ? face.forward.ToString() : "missing")} eyes={eyes} cam={(Camera.main != null ? Camera.main.transform.position.ToString() : "missing camera")}" 
