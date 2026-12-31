#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowWaterWheelProbe
    {
        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera, Action<bool,string> done)
        {
            var lab = UnityEngine.Object.FindAnyObjectByType<RainbowWaterWheelLab>();
            if (motor == null || input == null || camera == null || lab == null)
            { done(false, "Missing player, camera or water wheel."); yield break; }
            if (lab.Stage != 0) { done(false, "Fresh isolated wheel required."); yield break; }
            var skill = motor.GetComponent<SplatAbilityController>();
            if (skill == null) { done(false, "Missing water ability."); yield break; }
            string report = "Water wheel did not complete.";
            bool passed = false;
            try
            {
                // Staging only. All wheel turns use the ordinary water input and camera ray.
                Vector3 position = lab.TargetPosition + Vector3.back * 4f;
                if (Physics.Raycast(position + Vector3.up * 30, Vector3.down, out var ground, 70,
                    SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)) position.y = ground.point.y;
                motor.GetComponent<CharacterController>().enabled = false;
                motor.transform.position = position;
                motor.GetComponent<CharacterController>().enabled = true;
                Physics.SyncTransforms();
                yield return null;
                float until = Time.time + 35f, nextShot = 0;
                int initialHits = skill.WaterHitsForDiagnostics;
                while (lab.Stage < 3 && Time.time < until)
                {
                    // Clockwise to paddle 2, counterclockwise to paddles 4 and 3.
                    float side = lab.Stage == 0 ? .55f : -.55f;
                    Vector3 target = lab.TargetPosition + Vector3.up * 1.7f + Vector3.right * side;
                    Vector3 local = camera.transform.InverseTransformPoint(target);
                    float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                    float pitch = Mathf.Atan2(local.y, Mathf.Sqrt(local.x*local.x + local.z*local.z)) * Mathf.Rad2Deg;
                    input.DebugSetLook(new Vector2(Mathf.Clamp(yaw / 25f,-1,1), Mathf.Clamp(pitch / 20f,-1,1)));
                    if (Mathf.Abs(yaw) < 2f && Mathf.Abs(pitch) < 2f && Time.time >= nextShot)
                    {
                        input.DebugPulseWaterGun();
                        nextShot = Time.time + .8f;
                    }
                    yield return null;
                }
                int saved = PlayerProgressSave.GetFieldQuestStage(RainbowWaterWheelLab.RewardId);
                bool claimed = SecretWonderRegistry.Ensure().HasClaimed(RainbowWaterWheelLab.RewardId);
                passed = lab.Stage == 3 && saved == 3 && PlayerProgressSave.GetFieldDialAngle(RainbowWaterWheelLab.RewardId) == lab.Angle && claimed && skill.WaterHitsForDiagnostics > initialHits;
                report = $"Water wheel stage={lab.Stage}, angle={lab.Angle}, saved={saved}, claimed={claimed}, accepted hits={skill.WaterHitsForDiagnostics - initialHits}.";
            }
            finally { input.DebugClear(); }
            done(passed, report);
        }
    }
}
#endif
