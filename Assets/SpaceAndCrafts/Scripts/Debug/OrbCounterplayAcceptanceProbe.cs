#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class OrbCounterplayAcceptanceProbe
    {
        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera, Action<bool,string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || motor == null || input == null || camera == null)
            { done(false, "Isolated player and camera required."); yield break; }
            var orb = UnityEngine.Object.FindAnyObjectByType<ScrapDoomOrb>();
            if (orb == null) { done(false, "No active Doom Orb."); yield break; }
            var cc = motor.GetComponent<CharacterController>();
            var pos = orb.transform.position + Vector3.back * 4f;
            if (cc == null || !Physics.Raycast(pos + Vector3.up * 30f, Vector3.down, out var ground,
                70f, SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
            { done(false, "No ground for approach."); yield break; }
            float bottom = (cc.center.y - cc.height * .5f) * motor.transform.lossyScale.y;
            cc.enabled = false;
            motor.transform.position = ground.point + Vector3.up * (-bottom + cc.skinWidth + .1f);
            cc.enabled = true;
            motor.HardResetState();
            Physics.SyncTransforms();
            bool tell = false, cooled = false, stagger = false;
            int initial = orb.WaterShotsReceivedForDiagnostics;
            float deadline = Time.time + 15f, nextShot = 0f;
            try
            {
                while (Time.time < deadline && orb != null)
                {
                    tell |= orb.IsFusingForDiagnostics && orb.FuseProgressForDiagnostics > .25f;
                    if (tell && orb.WaterShotsReceivedForDiagnostics > initial)
                    {
                        cooled = orb.IsCooledFuseForDiagnostics;
                        float until = Time.time + .2f;
                        stagger = true;
                        while (Time.time < until && orb != null)
                        {
                            stagger &= orb.IsWaterStaggeredForDiagnostics && !orb.IsFusingForDiagnostics;
                            yield return null;
                        }
                        break;
                    }
                    var local = camera.transform.InverseTransformPoint(orb.transform.position + Vector3.up * .58f);
                    float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                    float pitch = Mathf.Atan2(local.y, Mathf.Sqrt(local.x*local.x + local.z*local.z)) * Mathf.Rad2Deg;
                    input.DebugSetLook(new Vector2(Mathf.Clamp(yaw/25f,-1f,1f), Mathf.Clamp(pitch/20f,-1f,1f)));
                    if (tell && Mathf.Abs(yaw)<3f && Mathf.Abs(pitch)<3f && Time.time >= nextShot)
                    { input.DebugPulseWaterGun(); nextShot = Time.time + .45f; }
                    yield return null;
                }
                done(tell && cooled && stagger, $"Fuse tell={tell}, cooled={cooled}, stagger={stagger}. Approach staged.");
            }
            finally { input.DebugClear(); }
        }
    }
}
#endif
