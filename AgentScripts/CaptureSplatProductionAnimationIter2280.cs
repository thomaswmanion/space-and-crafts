using System.IO;
using UnityEngine;
using UnityEditor;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.EditorTools;
var player=GameObject.FindGameObjectWithTag("Player");
var camera=Camera.main;
if(player==null||camera==null||!EditorApplication.isPlaying)return "blocked: live Arrival Player/MainCamera unavailable";
var reader=player.GetComponentInChildren<SpaceAndCrafts.Player.SplatInputReader>(true);
var motor=player.GetComponentInChildren<SpaceAndCrafts.Player.SplatMotor>(true);
var visual=SplatMeshyVisualMode.ResolveVisual(player.transform);
if(reader==null||motor==null||visual==null)return "blocked: production input/motor/visual unavailable";
Transform bill=null;
var billCount=0;
foreach(var t in visual.GetComponentsInChildren<Transform>(true))if(t.name==SplatBackwardCapBillProduction.BillObjectName){bill=t;billCount++;}
if(billCount!=1||bill.GetComponent<MeshFilter>()?.sharedMesh==null)return $"blocked: production bill count={billCount}";
var output=Path.GetFullPath("Logs/score-comparison/iter2280-splat-production-animation-review");
Directory.CreateDirectory(output);
var savedTarget=camera.targetTexture;
var previousActive=RenderTexture.active;
var rt=new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32);
var texture=new Texture2D(1280,720,TextureFormat.RGB24,false);
void Capture(string name){camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;texture.ReadPixels(new Rect(0,0,1280,720),0,0);texture.Apply(false,false);File.WriteAllBytes(Path.Combine(output,name+".png"),texture.EncodeToPNG());}
try
{
    var frame=Time.frameCount;
    await Wait.Until(()=>Time.frameCount>=frame+30,5000);
    Capture("01_idle");
    reader.DebugSetMove(new Vector2(0f,0.85f));
    frame=Time.frameCount;await Wait.Until(()=>Time.frameCount>=frame+24,5000);Capture("02_run");
    reader.DebugSetMove(new Vector2(0.85f,0f));
    frame=Time.frameCount;await Wait.Until(()=>Time.frameCount>=frame+22,5000);Capture("03_turn_run");
    reader.DebugSetMove(Vector2.zero);
    frame=Time.frameCount;await Wait.Until(()=>Time.frameCount>=frame+4,5000);
    reader.DebugPulseJump(true);
    frame=Time.frameCount;await Wait.Until(()=>Time.frameCount>=frame+12,5000);Capture("04_jump");
    frame=Time.frameCount;await Wait.Until(()=>Time.frameCount>=frame+14,5000);Capture("05_jump_apex");
    await Wait.Until(()=>motor.IsGrounded,5000);Capture("06_land");
    return $"production animation review captured; bill={bill.name} mesh={bill.GetComponent<MeshFilter>().sharedMesh.name} bounds={bill.GetComponent<Renderer>().bounds.size} groundedOnLanding={motor.IsGrounded}; output={output}";
}
finally
{
    reader.DebugClear();
    camera.targetTexture=savedTarget;
    RenderTexture.active=previousActive;
    rt.Release();Object.Destroy(rt);Object.Destroy(texture);
}
