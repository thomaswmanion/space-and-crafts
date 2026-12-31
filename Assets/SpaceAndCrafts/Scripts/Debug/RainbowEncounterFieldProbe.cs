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
    public static class RainbowEncounterFieldProbe
    {
        private static bool OrbDefeated(ScrapDoomOrb orb)
        {
            var collider = orb.GetComponent<Collider>();
            return collider != null && !collider.enabled;
        }

        private static bool Stage(SplatMotor motor, Vector3 position)
        {
            var controller = motor.GetComponent<CharacterController>();
            if (controller == null || !Physics.Raycast(position + Vector3.up * 30f, Vector3.down,
                out var hit, 70f, SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)) return false;
            float bottom = (controller.center.y - controller.height * .5f) * motor.transform.lossyScale.y;
            controller.enabled = false;
            motor.transform.position = hit.point + Vector3.up * (-bottom + controller.skinWidth + .1f);
            controller.enabled = true;
            motor.HardResetState();
            Physics.SyncTransforms();
            return true;
        }

        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera, Action<bool,string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || motor == null || input == null || camera == null)
            { done(false, "Isolated player and camera required."); yield break; }
            var patrols = UnityEngine.Object.FindAnyObjectByType<RainbowExpansePatrols>();
            var ability = motor.GetComponent<SplatAbilityController>();
            if (patrols == null || ability == null || patrols.PatrolCount < 2 || patrols.IsCleared(1))
            { done(false, "Fresh mixed patrol required."); yield break; }
            Vector3 center = patrols.PatrolCenter(1);
            if (!Stage(motor, center + Vector3.forward * 20f))
            { done(false, "Patrol approach has no ground."); yield break; }
            float deadline = Time.time + 12f;
            while (!patrols.IsSpawned(1) && Time.time < deadline) yield return null;
            if (!patrols.IsSpawned(1)) { done(false, "Mixed patrol did not spawn."); yield break; }
            ScrapDoomOrb orb = null;
            foreach (var candidate in patrols.GetComponentsInChildren<ScrapDoomOrb>())
                if (Vector3.Distance(candidate.transform.position, center) < 15f) { orb = candidate; break; }
            if (orb == null || !Stage(motor, orb.transform.position + Vector3.back * 4f))
            { done(false, "Mixed patrol orb or approach missing."); yield break; }
            bool cooled = false;
            int hits = ability.WaterHitsForDiagnostics;
            float nextShot = 0;
            deadline = Time.time + 20f;
            try
            {
                while (orb != null && Time.time < deadline)
                {
                    if (orb.IsCooledFuseForDiagnostics) cooled = true;
                    if (OrbDefeated(orb)) break;
                    Vector3 point = orb.transform.position + Vector3.up * .58f;
                    Vector3 local = camera.transform.InverseTransformPoint(point);
                    float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                    float pitch = Mathf.Atan2(local.y, Mathf.Sqrt(local.x*local.x + local.z*local.z)) * Mathf.Rad2Deg;
                    input.DebugSetLook(new Vector2(Mathf.Clamp(yaw/25f,-1,1), Mathf.Clamp(pitch/20f,-1,1)));
                    if ((orb.IsFusingForDiagnostics || cooled) && Mathf.Abs(yaw) < 2f && Mathf.Abs(pitch) < 2f && Time.time >= nextShot)
                    {
                        input.DebugPulseWaterGun();
                        nextShot = Time.time + .45f;
                    }
                    yield return null;
                }
                bool defeated = orb == null || OrbDefeated(orb);
                if (!cooled || !defeated || ability.WaterHitsForDiagnostics - hits < 2)
                {
                    done(false, $"Fuse cooled={cooled}, orb defeated={defeated}, accepted hits={ability.WaterHitsForDiagnostics-hits}.");
                    yield break;
                }
                var mites = patrols.GetComponentsInChildren<ScrapMite>();
                foreach (var mite in mites)
                {
                    if (mite == null || Vector3.Distance(mite.transform.position, center) > 15f) continue;
                    for (int attempt = 0; attempt < 5 && mite != null && !mite.IsDefeated; attempt++)
                    {
                        if (!Stage(motor, mite.transform.position + Vector3.back * 1.6f)) break;
                        float grounded = Time.time + 2f;
                        while (!motor.IsGrounded && Time.time < grounded) yield return null;
                        input.DebugPulseJump();
                        float airborne = Time.time + 1f;
                        while (motor.IsGrounded && Time.time < airborne) yield return null;
                        input.DebugSetJumpHeld(false);
                        input.DebugSetMove(Vector2.down);
                        input.DebugPulseJump(false);
                        float land = Time.time + 2f;
                        while (!motor.IsGrounded && Time.time < land)
                        {
                            if (mite == null || mite.IsDefeated) break;
                            var dir = Vector3.ProjectOnPlane(mite.transform.position - motor.transform.position, Vector3.up).normalized;
                            var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                            input.DebugSetMove(new Vector2(Vector3.Dot(dir, Vector3.Cross(Vector3.up, forward)), Vector3.Dot(dir, forward)));
                            yield return null;
                        }
                        input.DebugSetMove(Vector2.zero);
                        yield return null;
                    }
                }
                float award = Time.time + 4f;
                while (!patrols.IsCleared(1) && Time.time < award) yield return null;
                var loaded = PlayerProgressSave.Load();
                bool saved = loaded.claimedWonderIds != null && loaded.claimedWonderIds.Contains("rainbow_patrol_orchard")
                    && loaded.acquiredMaterialIds != null && loaded.acquiredMaterialIds.Contains(RainbowMaterialWorkshop.Resin);
                done(patrols.IsCleared(1) && saved,
                    $"Fuse cooled and orb defeated; mixed patrol cleared={patrols.IsCleared(1)}, disk claim and reward={saved}. Approaches staged.");
            }
            finally { input.DebugClear(); }
        }
    }
}
#endif
