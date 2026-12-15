using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using SpaceAndCrafts.Art;
var player = GameObject.FindGameObjectWithTag("Player");
var camera = Camera.main;
if (!EditorApplication.isPlaying || player == null || camera == null) return "blocked: live Player/camera unavailable";
var animator = SplatMeshyVisualMode.ResolveVisual(player.transform)?.GetComponentInChildren<Animator>(true);
if (animator == null || animator.runtimeAnimatorController == null) return "blocked: Animator unavailable";
var output = Path.GetFullPath("Logs/score-comparison/iter2305-splat-controlled-pose-ab");
Directory.CreateDirectory(output);
var oldTarget=camera.targetTexture; var oldActive=RenderTexture.active; var oldSpeed=animator.speed;
var rt=new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32); var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);
var behaviours=player.GetComponentsInChildren<MonoBehaviour>(true); var enabled=new bool[behaviours.Length];
for(var i=0;i<behaviours.Length;i++){enabled[i]=behaviours[i].enabled;behaviours[i].enabled=false;}
foreach(var parameter in animator.parameters) if(parameter.type==AnimatorControllerParameterType.Trigger) animator.ResetTrigger(parameter.nameHash);
void Capture(string name){camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply(false,false);File.WriteAllBytes(Path.Combine(output,name+".png"),tex.EncodeToPNG());}
async System.Threading.Tasks.Task Advance(int frames){var target=Time.frameCount+frames;await Wait.Until(()=>Time.frameCount>=target,3000,16);}
string State(){var state=animator.GetCurrentAnimatorStateInfo(0);var clips=animator.GetCurrentAnimatorClipInfo(0);return $"hash={state.fullPathHash};time={state.normalizedTime:0.00};clip={(clips.Length>0?clips[0].clip.name:"none")}";}
try
{
    var jumpHash=Animator.StringToHash("Base Layer.Jump");var locomotionHash=Animator.StringToHash("Base Layer.Locomotion");
    animator.speed=1f;animator.Play(jumpHash,0,0.55f);await Advance(3);animator.speed=0f;animator.Update(0f);var jumpState=State();Capture("01_jump_fall_055");
    animator.speed=1f;animator.Play(locomotionHash,0,0.05f);await Advance(3);animator.speed=0f;animator.Update(0f);var idleState=State();Capture("02_locomotion_005");
    animator.speed=1f;await Advance(12);animator.speed=0f;animator.Update(0f);var idleLoopState=State();Capture("03_locomotion_after_12f");
    return $"Jump {jumpState}; Idle {idleState}; IdleLoop {idleLoopState}; output={output}";
}
finally
{
    animator.speed=oldSpeed;for(var i=0;i<behaviours.Length;i++)if(behaviours[i]!=null)behaviours[i].enabled=enabled[i];camera.targetTexture=oldTarget;RenderTexture.active=oldActive;rt.Release();Object.Destroy(rt);Object.Destroy(tex);
}