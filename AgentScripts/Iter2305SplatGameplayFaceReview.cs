using System.IO;
using UnityEditor;
using UnityEngine;
var player=GameObject.FindGameObjectWithTag("Player");var camera=Camera.main;
if(!EditorApplication.isPlaying||player==null||camera==null)return "blocked: Play Mode player/camera unavailable";
var output=Path.GetFullPath("Logs/score-comparison/iter2305-splat-live-face-review");Directory.CreateDirectory(output);
var oldPosition=camera.transform.position;var oldRotation=camera.transform.rotation;var oldTarget=camera.targetTexture;var oldActive=RenderTexture.active;
var rt=new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32);var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);
void Capture(string name,Vector3 position,Vector3 target){camera.targetTexture=rt;camera.transform.position=position;camera.transform.rotation=Quaternion.LookRotation(target-position,Vector3.up);camera.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply(false,false);File.WriteAllBytes(Path.Combine(output,name+".png"),tex.EncodeToPNG());}
try
{
    var focus=player.transform.position+Vector3.up*0.78f;
    Capture("01_front",player.transform.position+new Vector3(0f,1.05f,2.3f),focus);
    Capture("02_threequarter",player.transform.position+new Vector3(1.85f,0.95f,1.8f),focus);
    Capture("03_side",player.transform.position+new Vector3(2.3f,0.9f,0f),focus);
    return $"captured live front/three-quarter/side Splat views at {player.transform.position}; output={output}";
}
finally
{
    camera.targetTexture=oldTarget;camera.transform.position=oldPosition;camera.transform.rotation=oldRotation;RenderTexture.active=oldActive;rt.Release();Object.Destroy(rt);Object.Destroy(tex);
}