using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.Player;
var player = GameObject.FindGameObjectWithTag("Player");
var motor = player != null ? player.GetComponentInChildren<SplatMotor>(true) : null;
var input = player != null ? player.GetComponentInChildren<SplatInputReader>(true) : null;
var driver = player != null ? SplatMeshyAnimatorDriver.FindForPlayer(player.transform) : null;
var visual = player != null ? SplatMeshyVisualMode.ResolveVisual(player.transform) : null;
var animator = visual != null ? visual.GetComponentInChildren<Animator>(true) : null;
var camera = Camera.main;
if (!EditorApplication.isPlaying || !SpaceAndCrafts.Core.PersistentStoragePaths.IsEditorIsolatedSessionActive
    || player == null || motor == null || input == null || driver == null || animator == null || camera == null)
    return "blocked: Play Mode, isolated save, or active Splat rig unavailable";
string F(float x) => x.ToString("0.000", CultureInfo.InvariantCulture);
Transform FindDeep(Transform root, string name)
{
    if (root == null) return null;
    if (root.name == name) return root;
    for (var i = 0; i < root.childCount; i++) { var hit = FindDeep(root.GetChild(i), name); if (hit != null) return hit; }
    return null;
}
var body = FindDeep(visual, "Body");
var armL = FindDeep(visual, "LeftArm");
var armR = FindDeep(visual, "RightArm");
var bones = visual.GetComponentsInChildren<Transform>(true);
var previous = new Quaternion[bones.Length];
for (var i=0; i<bones.Length; i++) previous[i] = bones[i].localRotation;
float PoseDelta()
{
    var sum=0f;
    for (var i=0; i<bones.Length; i++) { var q=bones[i].localRotation; sum += Quaternion.Angle(previous[i],q); previous[i]=q; }
    return sum / Math.Max(1,bones.Length);
}
var directory=Path.GetFullPath("Logs/score-comparison/iter2538-craft-launch-pose");
Directory.CreateDirectory(directory);
var oldTarget=camera.targetTexture; var oldActive=RenderTexture.active;
var rt=new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32); var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);
void Capture(string name){camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply(false,false);File.WriteAllBytes(Path.Combine(directory,name+".png"),tex.EncodeToPNG());}
var csv=new StringBuilder("elapsed,grounded,verticalVelocity,normalized,clip,bodyEuler,leftArmEuler,rightArmEuler,poseDelta\n");
async System.Threading.Tasks.Task NextFrame(){var next=Time.frameCount+1;await Wait.Until(()=>Time.frameCount>=next,2500,16);}
try
{
    input.DebugClear();
    await Wait.Until(()=>motor.IsGrounded,6000);
    await NextFrame();
    var start=Time.time;
    driver.TriggerUseInvention();
    var direction=new Vector3(0f,1.5f,1f).normalized*34f;
    motor.ApplyCraftedLaunch(direction);
    var captures=new bool[5]; var captureTimes=new[]{0.08f,0.38f,0.72f,1.05f,1.35f};
    for(var i=0;i<150;i++)
    {
        await NextFrame();
        var elapsed=Time.time-start;
        var state=animator.GetCurrentAnimatorStateInfo(0);
        var clips=animator.GetCurrentAnimatorClipInfo(0);
        var clip=clips.Length>0 && clips[0].clip!=null?clips[0].clip.name:"none";
        var bodyEuler=body!=null?body.localRotation.eulerAngles:Vector3.zero;
        var leftEuler=armL!=null?armL.localRotation.eulerAngles:Vector3.zero;
        var rightEuler=armR!=null?armR.localRotation.eulerAngles:Vector3.zero;
        var delta=PoseDelta();
        csv.Append(F(elapsed)).Append(',').Append(motor.IsGrounded?1:0).Append(',').Append(F(motor.VerticalVelocity)).Append(',').Append(F(state.normalizedTime)).Append(',').Append(clip).Append(',').Append(bodyEuler.ToString("F1")).Append(',').Append(leftEuler.ToString("F1")).Append(',').Append(rightEuler.ToString("F1")).Append(',').Append(F(delta)).AppendLine();
        for(var c=0;c<captureTimes.Length;c++) if(!captures[c] && elapsed>=captureTimes[c]) { Capture("t"+F(captureTimes[c])); captures[c]=true; }
        if(elapsed>0.25f && motor.IsGrounded) break;
    }
    File.WriteAllText(Path.Combine(directory,"trace.csv"),csv.ToString());
    await NextFrame(); Capture("landed");
    return "elapsed="+F(Time.time-start)+"s grounded="+motor.IsGrounded+" finalVelocity="+F(motor.VerticalVelocity)+" useState="+driver.RuntimeClipNameForDiagnostics+" body="+(body!=null)+" arms="+(armL!=null&&armR!=null)+" samples="+csv.ToString().Split('\n').Length+" path="+directory;
}
finally
{
    input.DebugClear(); camera.targetTexture=oldTarget; RenderTexture.active=oldActive; rt.Release(); UnityEngine.Object.Destroy(rt); UnityEngine.Object.Destroy(tex);
}
