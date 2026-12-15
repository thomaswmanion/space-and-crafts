using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.Player;

var player = GameObject.FindGameObjectWithTag("Player");
if (player == null || !EditorApplication.isPlaying) return "blocked: live Play Mode Player missing";
var reader = player.GetComponentInChildren<SplatInputReader>(true);
var motor = player.GetComponentInChildren<SplatMotor>(true);
var visual = SplatMeshyVisualMode.ResolveVisual(player.transform);
var animator = visual != null ? visual.GetComponentInChildren<Animator>(true) : null;
if (reader == null || motor == null || animator == null) return $"blocked: input={reader != null} motor={motor != null} animator={animator != null}";
var outputPath = Path.GetFullPath("Logs/score-comparison/iter2304-production-jump-state-trace.csv");
Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
var csv = new StringBuilder("trial,frame,time,grounded,rootY,verticalVelocity,stateHash,stateTime,stateLength,transition,clip,clipLength,poseDeltaDegrees\n");
var bones = animator.GetComponentsInChildren<Transform>(true);
var previousRotations = new Quaternion[bones.Length];
float PoseDelta()
{
    var sum = 0f;
    for (var i = 0; i < bones.Length; i++)
    {
        var current = bones[i].localRotation;
        sum += Quaternion.Angle(previousRotations[i], current);
        previousRotations[i] = current;
    }
    return sum / Math.Max(1, bones.Length);
}
string F(float value) => value.ToString("0.0000", CultureInfo.InvariantCulture);
async System.Threading.Tasks.Task<string> RunTrial(string label, bool holdAfterPress)
{
    reader.DebugClear();
    await Wait.Until(() => motor.IsGrounded, 6000);
    var settleFrame = Time.frameCount;
    await Wait.Until(() => Time.frameCount >= settleFrame + 18, 3000, 16);
    var startFrame = Time.frameCount;
    reader.DebugPulseJump(holdAfterPress);
    var airborneFrames = 0;
    var terminalJumpAirFrames = 0;
    var terminalPoseQuietFrames = 0;
    var maxJumpNormalized = 0f;
    var quietPoseFrames = 0;
    var maxNormalized = 0f;
    var maxRise = player.transform.position.y;
    var trialFrames = holdAfterPress ? 170 : 170;
    for (var i = 0; i < trialFrames; i++)
    {
        if (holdAfterPress && i == 12) reader.DebugClear();
        var targetFrame = Time.frameCount + 1;
        await Wait.Until(() => Time.frameCount >= targetFrame, 2500, 16);
        var state = animator.GetCurrentAnimatorStateInfo(0);
        var clips = animator.GetCurrentAnimatorClipInfo(0);
        var clip = clips.Length > 0 ? clips[0].clip : null;
        var normalized = state.normalizedTime;
        if (normalized > maxNormalized) maxNormalized = normalized;
        if (clip != null && clip.name.IndexOf("Jump", StringComparison.OrdinalIgnoreCase) >= 0 && normalized > maxJumpNormalized) maxJumpNormalized = normalized;
        if (!motor.IsGrounded) airborneFrames++;
        if (!motor.IsGrounded && clip != null && clip.name.IndexOf("Jump", StringComparison.OrdinalIgnoreCase) >= 0 && normalized >= 0.98f) terminalJumpAirFrames++;
        maxRise = Math.Max(maxRise, player.transform.position.y);
        var poseDelta = PoseDelta();
        quietPoseFrames = poseDelta <= 0.02f ? quietPoseFrames + 1 : 0;
        terminalPoseQuietFrames = !motor.IsGrounded && clip != null && clip.name.IndexOf("Jump", StringComparison.OrdinalIgnoreCase) >= 0 && normalized >= 0.98f && poseDelta <= 0.02f ? terminalPoseQuietFrames + 1 : 0;
        csv.Append(label).Append(',').Append(Time.frameCount).Append(',').Append(F(Time.time)).Append(',')
            .Append(motor.IsGrounded ? 1 : 0).Append(',').Append(F(player.transform.position.y)).Append(',').Append(F(motor.VerticalVelocity)).Append(',')
            .Append(state.fullPathHash).Append(',').Append(F(normalized)).Append(',').Append(F(state.length)).Append(',')
            .Append(animator.IsInTransition(0) ? 1 : 0).Append(',').Append(clip != null ? clip.name : "none").Append(',')
            .Append(F(clip != null ? clip.length : 0f)).Append(',').Append(F(poseDelta)).AppendLine();
        if (i > 15 && motor.IsGrounded) break;
    }
    reader.DebugClear();
    await Wait.Until(() => motor.IsGrounded, 6000);
    return $"{label}: frames={Time.frameCount-startFrame}, airborneFrames={airborneFrames}, terminalJumpAirFrames={terminalJumpAirFrames}, maxRootY={F(maxRise)}, maxJumpNormalizedTime={F(maxJumpNormalized)}, terminalPoseQuietFrames={terminalPoseQuietFrames}";
}
try
{
    await Wait.Until(() => motor.IsGrounded, 6000);
    await Wait.Until(() => Time.frameCount > 0, 2000);
    var tap = await RunTrial("tap", false);
    await Wait.Until(() => motor.IsGrounded, 6000);
    var held = await RunTrial("held12f", true);
    File.WriteAllText(outputPath, csv.ToString());
    return tap + "\n" + held + "\ntrace=" + outputPath;
}
finally
{
    reader.DebugClear();
}