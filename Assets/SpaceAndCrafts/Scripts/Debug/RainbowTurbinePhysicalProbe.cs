#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowTurbinePhysicalProbe
    {
        private static void Stage(SplatMotor motor, Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 15f, Vector3.down, out var hit, 40f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
                p.y = hit.point.y + .12f;
            var controller = motor.GetComponent<CharacterController>();
            controller.enabled = false;
            motor.transform.position = p;
            controller.enabled = true;
            motor.HardResetState();
            Physics.SyncTransforms();
        }

        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera, Action<bool,string> done)
        {
            var survey = UnityEngine.Object.FindAnyObjectByType<RainbowTurbineSurvey>();
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || motor == null || input == null
                || camera == null || survey == null || survey.IsComplete
                || PlayerProgressSave.GetFieldQuestStage(RainbowTurbineSurvey.RewardId) != 0)
            { done(false, "Fresh isolated survey and player required."); yield break; }
            try
            {
                for (int i = 0; i < 2; i++)
                {
                    var unit = survey.transform.Find("Survey turbine " + (i + 1));
                    var inlet = unit != null ? unit.Find("Water inlet") : null;
                    if (inlet == null) { done(false, "Missing inlet."); yield break; }
                    Stage(motor, unit.position + Vector3.back * 2f);
                    float until = Time.time + 6f, nextShot = 0;
                    int mask = (1 << (i + 1)) - 1;
                    while (PlayerProgressSave.GetFieldQuestStage(RainbowTurbineSurvey.RewardId) != mask && Time.time < until)
                    {
                        var local = camera.transform.InverseTransformPoint(inlet.position);
                        float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                        float pitch = Mathf.Atan2(local.y, Mathf.Sqrt(local.x*local.x + local.z*local.z)) * Mathf.Rad2Deg;
                        input.DebugSetLook(new Vector2(Mathf.Clamp(yaw/25f,-1,1), Mathf.Clamp(pitch/20f,-1,1)));
                        if (Mathf.Abs(yaw) < 2f && Mathf.Abs(pitch) < 2f && Time.time >= nextShot)
                        { input.DebugPulseWaterGun(); nextShot = Time.time + .7f; }
                        yield return null;
                    }
                    input.DebugClear();
                    if (PlayerProgressSave.GetFieldQuestStage(RainbowTurbineSurvey.RewardId) != mask)
                    { done(false, "Water input did not activate turbine " + i); yield break; }
                }
                var last = survey.transform.Find("Survey turbine 3");
                if (last == null) { done(false, "Missing final turbine."); yield break; }
                Stage(motor, last.position + Vector3.forward * 2.4f);
                yield return null;
                motor.ApplyCraftedLaunch(Vector3.up * 7f);
                float deadline = Time.time + 4f;
                while (!survey.IsComplete && Time.time < deadline) yield return null;
                bool saved = PlayerProgressSave.GetFieldQuestStage(RainbowTurbineSurvey.RewardId) == 7;
                done(survey.IsComplete && saved && motor.LastLandingFromCraftedLaunch,
                    $"Water input activated two turbines; crafted launch landing={motor.LastLandingFromCraftedLaunch}, complete={survey.IsComplete}, saved mask={saved}, landing={motor.LastLandingPosition:F2}, feet={motor.LastLandingFeetY:F2}, intended pad={last.position + Vector3.forward * 2.4f:F2}. Launch issued via motor API.");
            }
            finally { input.DebugClear(); }
        }
    }
}
#endif
