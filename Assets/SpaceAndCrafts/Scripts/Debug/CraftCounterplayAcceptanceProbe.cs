#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class CraftCounterplayAcceptanceProbe
    {
        private static bool Stage(SplatMotor motor, Vector3 position)
        {
            var cc = motor.GetComponent<CharacterController>();
            if (cc == null || !Physics.Raycast(position + Vector3.up * 30f, Vector3.down,
                out var hit, 70f, SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)) return false;
            float bottom = (cc.center.y - cc.height * .5f) * motor.transform.lossyScale.y;
            cc.enabled = false;
            motor.transform.position = hit.point + Vector3.up * (-bottom + cc.skinWidth + .1f);
            cc.enabled = true;
            motor.HardResetState();
            Physics.SyncTransforms();
            return true;
        }

        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera, Action<bool,string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || motor == null || input == null || camera == null)
            { done(false, "Isolated player and camera required."); yield break; }
            var patrols = UnityEngine.Object.FindAnyObjectByType<RainbowExpansePatrols>();
            if (patrols == null || patrols.PatrolCount < 4 || patrols.IsCleared(3))
            { done(false, "Fresh mixed patrol required."); yield break; }
            var center = patrols.PatrolCenter(3);
            if (!Stage(motor, center + Vector3.forward * 20f))
            { done(false, "Patrol approach unavailable."); yield break; }
            float spawnDeadline = Time.time + 12f;
            while (!patrols.IsSpawned(3) && Time.time < spawnDeadline) yield return null;
            ScrapMite mite = null;
            ScrapSpitter pencil = null;
            for (int i = 0; i < patrols.ActorCount(3); i++)
            {
                var actor = patrols.Actor(3, i);
                if (actor == null) continue;
                if (mite == null) mite = actor.GetComponent<ScrapMite>();
                if (pencil == null) pencil = actor.GetComponent<ScrapSpitter>();
            }
            if (mite == null || pencil == null) { done(false, "Mixed patrol requires scissors and pencil."); yield break; }
            try
            {
                for (int kind = 0; kind < 2; kind++)
                {
                    var target = kind == 0 ? mite.transform : pencil.transform;
                    if (!Stage(motor, target.position + Vector3.back * 4f))
                    { done(false, "No ground for encounter."); yield break; }
                    int initial = kind == 0 ? mite.WaterStrikeInterruptCountForDiagnostics : pencil.WaterShotsReceivedForDiagnostics;
                    int fireCount = pencil.FireCountForDiagnostics;
                    bool told = false, interrupted = false, opening = false;
                    float deadline = Time.time + 12f, nextShot = 0f;
                    while (Time.time < deadline && target != null)
                    {
                        bool tell = kind == 0 ? mite.IsWaterInterruptibleStrike : pencil.WindupWeight > .5f && pencil.IsAimLockedForDiagnostics;
                        told |= tell;
                        bool hit = kind == 0 ? mite.WaterStrikeInterruptCountForDiagnostics > initial
                            : pencil.WaterShotsReceivedForDiagnostics > initial;
                        if (told && hit)
                        {
                            interrupted = true;
                            opening = kind == 0 ? mite.IsWaterStrikeRecovery : pencil.IsWaterStaggeredForDiagnostics && pencil.FireCountForDiagnostics == fireCount && pencil.NextFireDelayForDiagnostics > 1.15f;
                            float observeUntil = Time.time + .25f;
                            while (Time.time < observeUntil && target != null)
                            {
                                opening &= kind == 0 ? mite.IsWaterStrikeRecovery
                                    : pencil.IsWaterStaggeredForDiagnostics && pencil.FireCountForDiagnostics == fireCount;
                                yield return null;
                            }
                            break;
                        }
                        Vector3 local = camera.transform.InverseTransformPoint(target.position + Vector3.up * .85f);
                        float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                        float pitch = Mathf.Atan2(local.y, Mathf.Sqrt(local.x*local.x + local.z*local.z)) * Mathf.Rad2Deg;
                        input.DebugSetLook(new Vector2(Mathf.Clamp(yaw/25f,-1f,1f), Mathf.Clamp(pitch/20f,-1f,1f)));
                        if (tell && Mathf.Abs(yaw)<3f && Mathf.Abs(pitch)<3f && Time.time >= nextShot)
                        { input.DebugPulseWaterGun(); nextShot = Time.time + .45f; }
                        yield return null;
                    }
                    input.DebugClear();
                    if (!told || !interrupted || !opening)
                    { done(false, $"Kind={kind}: tell={told}, interrupted={interrupted}, opening={opening}."); yield break; }
                }
                done(true, "Scissors and pencil windups interrupted by aimed production water input; recovery observed. Approaches staged.");
            }
            finally { input.DebugClear(); }
        }
    }
}
#endif
