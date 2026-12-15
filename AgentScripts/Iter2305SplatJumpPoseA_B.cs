using System.IO;
using UnityEditor;
using UnityEngine;
using SpaceAndCrafts.Player;
var player = GameObject.FindGameObjectWithTag("Player");
var camera = Camera.main;
if (!EditorApplication.isPlaying || player == null || camera == null) return "blocked: live Player/camera unavailable";
var animator = player.GetComponentInChildren<Animator>(true);
if (animator == null || animator.runtimeAnimatorController == null) return "blocked: Animator unavailable";
var output = Path.GetFullPath("Logs/score-comparison/iter2305-splat-pose-ab");
Directory.CreateDirectory(output);
var oldTarget = camera.targetTexture;
var oldActive = RenderTexture.active;
var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
var behaviours = player.GetComponentsInChildren<MonoBehaviour>(true);
var enabled = new bool[behaviours.Length];
for (var i=0;i<behaviours.Length;i++){enabled[i]=behaviours[i].enabled;behaviours[i].enabled=false;}
void Capture(string name){camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply(false,false);File.WriteAllBytes(Path.Combine(output,name+".png"),tex.EncodeToPNG());}
try
{
    var baseLayer=0;
    animator.Play("Base Layer.Jump",baseLayer,0.55f); animator.Update(0f); Capture("01_jump_fall_055");
    animator.Play("Base Layer.Locomotion",baseLayer,0f); animator.Update(0f); Capture("02_locomotion_000");
    animator.Update(0.20f); Capture("03_locomotion_020");
    animator.Update(0.20f); Capture("04_locomotion_040");
    return $"captured matched-camera pose A/B at root={player.transform.position}; output={output}";
}
finally
{
    for(var i=0;i<behaviours.Length;i++)if(behaviours[i]!=null)behaviours[i].enabled=enabled[i];
    camera.targetTexture=oldTarget;RenderTexture.active=oldActive;rt.Release();Object.Destroy(rt);Object.Destroy(tex);
}