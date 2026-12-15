using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.Player;
var player = GameObject.FindGameObjectWithTag("Player");
var camera = Camera.main;
if (player == null || camera == null || !EditorApplication.isPlaying) return "blocked: live Player/MainCamera unavailable";
var reader = player.GetComponentInChildren<SplatInputReader>(true);
var motor = player.GetComponentInChildren<SplatMotor>(true);
var visual = SplatMeshyVisualMode.ResolveVisual(player.transform);
var animator = visual != null ? visual.GetComponentInChildren<Animator>(true) : null;
if (reader == null || motor == null || animator == null) return "blocked: input/motor/animator unavailable";
var directory = Path.GetFullPath("Logs/score-comparison/iter2305-splat-air-loop-candidate");
Directory.CreateDirectory(directory);
var oldTarget = camera.targetTexture;
var oldActive = RenderTexture.active;
var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
void Capture(string name)
{
    camera.targetTexture = rt;
    camera.Render();
    RenderTexture.active = rt;
    tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
    tex.Apply(false, false);
    File.WriteAllBytes(Path.Combine(directory, name + ".png"), tex.EncodeToPNG());
}
async System.Threading.Tasks.Task<int> Advance(int frames)
{
    var target = Time.frameCount + frames;
    await Wait.Until(() => Time.frameCount >= target, 4000, 16);
    return Time.frameCount;
}
try
{
    reader.DebugClear();
    await Wait.Until(() => motor.IsGrounded, 6000);
    await Advance(36);
    var startY = player.transform.position.y;
    reader.DebugPulseJump(true);
    await Advance(12);
    reader.DebugClear();
    var jumpHash = Animator.StringToHash("Base Layer.Jump");
    var locomotionHash = Animator.StringToHash("Base Layer.Locomotion");
    var sawJump = false;
    var baselineCaptured = false;
    var candidateCaptured = false;
    var candidatePoseDelta = -1f;
    var bones = animator.GetComponentsInChildren<Transform>(true);
    var previous = new Quaternion[bones.Length];
    for (var i = 0; i < 100 && !motor.IsGrounded; i++)
    {
        var next = Time.frameCount + 1;
        await Wait.Until(() => Time.frameCount >= next, 2500, 16);
        var state = animator.GetCurrentAnimatorStateInfo(0);
        var clips = animator.GetCurrentAnimatorClipInfo(0);
        var clipName = clips.Length > 0 && clips[0].clip != null ? clips[0].clip.name : "none";
        var isJump = state.fullPathHash == jumpHash || clipName.IndexOf("Jump", StringComparison.OrdinalIgnoreCase) >= 0;
        if (isJump) sawJump = true;
        if (isJump && !motor.IsGrounded && motor.VerticalVelocity < -1f && state.normalizedTime >= 0.45f && !baselineCaptured)
        {
            Capture("01_current_static_fall_pose");
            baselineCaptured = true;
            animator.CrossFadeInFixedTime(locomotionHash, 0.10f, 0, 0f);
            await Advance(8);
            float sum = 0f;
            for (var b = 0; b < bones.Length; b++)
            {
                var current = bones[b].localRotation;
                sum += Quaternion.Angle(previous[b], current);
                previous[b] = current;
            }
            candidatePoseDelta = sum / Math.Max(1, bones.Length);
            Capture("02_candidate_locomotion_loop_during_fall");
            candidateCaptured = true;
        }
    }
    await Wait.Until(() => motor.IsGrounded, 6000);
    Capture("03_landing");
    return $"sawJump={sawJump}; baselineCapture={baselineCaptured}; candidateCapture={candidateCaptured}; candidatePoseDeltaDeg={candidatePoseDelta:0.000}; airborneEndY={player.transform.position.y:0.000}; startY={startY:0.000}; captures={directory}";
}
finally
{
    reader.DebugClear();
    camera.targetTexture = oldTarget;
    RenderTexture.active = oldActive;
    rt.Release();
    Object.Destroy(rt);
    Object.Destroy(tex);
}