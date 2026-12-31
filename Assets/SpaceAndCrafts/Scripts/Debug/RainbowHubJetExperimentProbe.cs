#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowHubJetExperimentProbe
    {
        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera, Action<bool,string> done)
        {
            var experiment = UnityEngine.Object.FindAnyObjectByType<RainbowHubJetExperiment>();
            var controller = motor != null ? motor.GetComponent<CharacterController>() : null;
            var ability = motor != null ? motor.GetComponent<SplatAbilityController>() : null;
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || experiment == null || experiment.IsComplete
                || motor == null || input == null || camera == null || controller == null || ability == null)
            { done(false, "Fresh isolated experiment and player required."); yield break; }
            if (!RainbowHubJetAtlasProbe.Run(out var initialAtlas))
            { done(false, initialAtlas); yield break; }

            var position = new Vector3(-85f, 0f, 20f);
            if (!Physics.Raycast(position + Vector3.up * 30f, Vector3.down, out var ground, 60f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
            { done(false, "Hub jet staging ground missing."); yield break; }
            position.y = ground.point.y + .08f;
            var go = new GameObject("Isolated portable jet probe");
            go.transform.position = position;
            var jet = go.AddComponent<RainbowPressureJet>();
            jet.BindPortableRecord(new PortableCraftRecord { id = RainbowFieldPairInventions.JetId, position = position });
            int rate = Time.captureFramerate;
            Time.captureFramerate = 30;
            try
            {
                var start = position - Vector3.forward * 1.7f;
                if (!Physics.Raycast(start + Vector3.up * 15f, Vector3.down, out var startGround, 35f,
                    SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
                { done(false, "Jet approach ground missing."); yield break; }
                start.y = startGround.point.y + .15f;
                controller.enabled = false;
                motor.transform.position = start;
                controller.enabled = true;
                motor.HardResetState();
                Physics.SyncTransforms();
                float until = Time.time + 12f, nextShot = 0f;
                while (Time.time < until && (!experiment.HasLanding || jet.LaunchCountForDiagnostics == 0))
                {
                    var local = camera.transform.InverseTransformPoint(jet.TargetPosition);
                    float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                    float pitch = Mathf.Atan2(local.y, Mathf.Sqrt(local.x*local.x + local.z*local.z)) * Mathf.Rad2Deg;
                    input.DebugSetLook(new Vector2(Mathf.Clamp(yaw / 25f, -1f, 1f), Mathf.Clamp(pitch / 20f, -1f, 1f)));
                    if (experiment.HasLanding && local.z > 0 && Mathf.Abs(yaw) < 2f && Mathf.Abs(pitch) < 2f && Time.time >= nextShot)
                    { input.DebugPulseWaterGun(); nextShot = Time.time + .7f; }
                    yield return null;
                }
                bool fired = jet.LaunchCountForDiagnostics > 0 && ability.LastWaterReactiveTargetTypeForDiagnostics == nameof(RainbowPressureJet);
                if (!fired) { done(false, $"Landing={experiment.HasLanding}, launches={jet.LaunchCountForDiagnostics}, target={ability.LastWaterReactiveTargetTypeForDiagnostics}."); yield break; }
                if (!RainbowHubJetAtlasProbe.Run(out var landingAtlas))
                { done(false, landingAtlas); yield break; }
                until = Time.time + 4f;
                while (!experiment.IsComplete && Time.time < until)
                {
                    var delta = experiment.LandingPosition - motor.transform.position;
                    delta.y = 0f;
                    var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                    var right = Vector3.Cross(Vector3.up, forward);
                    var dir = delta.normalized * Mathf.Clamp01(delta.magnitude);
                    input.DebugSetLook(Vector2.zero);
                    input.DebugSetMove(new Vector2(Vector3.Dot(dir, right), Vector3.Dot(dir, forward)));
                    yield return null;
                }
                var saved = PlayerProgressSave.Load();
                bool claimed = saved.claimedWonderIds != null && saved.claimedWonderIds.Contains(RainbowHubJetExperiment.RewardId);
                var landingOffset = Vector3.ProjectOnPlane(motor.LastLandingPosition - experiment.LandingPosition, Vector3.up).magnitude;
                done(experiment.IsComplete && claimed, $"Water launch={fired}, landing={experiment.IsComplete}, saved={claimed}, grounded={motor.IsGrounded}, crafted={motor.LastLandingFromCraftedLaunch}, landing offset={landingOffset:F2}m. {initialAtlas} {landingAtlas} Staged jet/player; debug-driven movement and water.");
            }
            finally
            {
                input.DebugClear();
                Time.captureFramerate = rate;
                UnityEngine.Object.Destroy(go);
            }
        }
    }
}
#endif
