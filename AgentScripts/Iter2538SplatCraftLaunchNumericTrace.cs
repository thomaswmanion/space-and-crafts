using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.Player;
var player=GameObject.FindGameObjectWithTag("Player"); var motor=player!=null?player.GetComponentInChildren<SplatMotor>(true):null;
var input=player!=null?player.GetComponentInChildren<SplatInputReader>(true):null;
var driver=player!=null?SplatMeshyAnimatorDriver.FindForPlayer(player.transform):null;
var visual=player!=null?SplatMeshyVisualMode.ResolveVisual(player.transform):null;
var animator=visual!=null?visual.GetComponentInChildren<Animator>(true):null;
if(!EditorApplication.isPlaying||!SpaceAndCrafts.Core.PersistentStoragePaths.IsEditorIsolatedSessionActive||player==null||motor==null||input==null||driver==null||animator==null) return "blocked: isolated active player rig unavailable";
string F(float x)=>x.ToString("0.0000",CultureInfo.InvariantCulture);
Transform FindDeep(Transform root,string name){if(root==null)return null;if(root.name==name)return root;for(var i=0;i<root.childCount;i++){var found=FindDeep(root.GetChild(i),name);if(found!=null)return found;}return null;}
var body=FindDeep(visual,"Body");var left=FindDeep(visual,"LeftArm");var right=FindDeep(visual,"RightArm");
Quaternion bPrev=body.localRotation,lPrev=left.localRotation,rPrev=right.localRotation;
var path=Path.GetFullPath("Logs/score-comparison/iter2538-craft-launch-pose/numeric.csv");var csv=new StringBuilder("elapsed,grounded,verticalVelocity,state,normalized,clip,bodyPitchDelta,bodyRollDelta,leftReachDelta,leftSplayDelta,rightReachDelta,rightSplayDelta,poseDelta\n");
async System.Threading.Tasks.Task NextFrame(){var target=Time.frameCount+1;await Wait.Until(()=>Time.frameCount>=target,2500,16);}
try{
input.DebugClear();await Wait.Until(()=>motor.IsGrounded,6000);await NextFrame();var start=Time.time;driver.TriggerUseInvention();motor.ApplyCraftedLaunch(new Vector3(0f,1.5f,1f).normalized*34f);
for(var i=0;i<160;i++){await NextFrame();var b=body.localRotation;var l=left.localRotation;var r=right.localRotation;var state=animator.GetCurrentAnimatorStateInfo(0);var clips=animator.GetCurrentAnimatorClipInfo(0);var clip=clips.Length>0?clips[0].clip.name:"none";var pose=PoseDelta();var be=(Quaternion.Inverse(bPrev)*b).eulerAngles;var le=(Quaternion.Inverse(lPrev)*l).eulerAngles;var re=(Quaternion.Inverse(rPrev)*r).eulerAngles;csv.Append(F(Time.time-start)).Append(',').Append(motor.IsGrounded?1:0).Append(',').Append(F(motor.VerticalVelocity)).Append(',').Append(state.fullPathHash).Append(',').Append(F(state.normalizedTime)).Append(',').Append(clip).Append(',').Append(F(Mathf.DeltaAngle(0f,be.x))).Append(',').Append(F(Mathf.DeltaAngle(0f,be.z))).Append(',').Append(F(Mathf.DeltaAngle(0f,le.x))).Append(',').Append(F(Mathf.DeltaAngle(0f,le.z))).Append(',').Append(F(Mathf.DeltaAngle(0f,re.x))).Append(',').Append(F(Mathf.DeltaAngle(0f,re.z))).Append(',').Append(F(pose)).AppendLine();bPrev=b;lPrev=l;rPrev=r;if(Time.time-start>0.2f&&motor.IsGrounded)break;}
File.WriteAllText(path,csv.ToString());return "trace="+path+" elapsed="+F(Time.time-start)+" body="+body.name+" arms="+left.name+"/"+right.name+" grounded="+motor.IsGrounded;
}finally{input.DebugClear();}
float PoseDelta(){var sum=Quaternion.Angle(bPrev,body.localRotation)+Quaternion.Angle(lPrev,left.localRotation)+Quaternion.Angle(rPrev,right.localRotation);return sum/3f;}
