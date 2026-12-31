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
    public static class RainbowPencilDodgeProbe
    {
        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || motor == null || input == null)
            { done(false, "Isolated player required."); yield break; }
            var respawn = motor.GetComponent<PlayerRespawn>();
            var controller = motor.GetComponent<CharacterController>();
            if (respawn == null || controller == null)
            { done(false, "Player collision or knockback handler missing."); yield break; }
            GameObject shot = null;
            GameObject floor = null;
            Vector3 originalPosition = motor.transform.position;
            try
            {
                int hits = respawn.KnockbackEventCountForDiagnostics;
                var camera = Camera.main;
                if (camera == null) { done(false, "Camera required for a lateral dodge."); yield break; }
                // Isolate collision from scenery so a blocked projectile cannot
                // masquerade as a successful dodge.
                floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.name = "Isolated projectile test floor";
                floor.transform.position = new Vector3(3000f, respawn.CheckpointPosition.y, 3000f);
                floor.transform.localScale = new Vector3(60f, .5f, 60f);
                Vector3 stage = floor.transform.position + Vector3.up * .4f;
                controller.enabled = false;
                motor.transform.position = stage;
                controller.enabled = true;
                motor.HardResetState();
                Physics.SyncTransforms();
                var flightDirection = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                Vector3 target = controller.transform.TransformPoint(controller.center);
                shot = Launch(target - flightDirection * 6.5f, target, motor);
                input.DebugSetMove(Vector2.zero);
                float end = Time.time + 3f;
                while (shot != null && Time.time < end) yield return null;
                bool stationaryHit = respawn.KnockbackEventCountForDiagnostics > hits;
                if (shot != null) UnityEngine.Object.Destroy(shot);
                input.DebugClear();
                end = Time.time + 3f;
                while (Time.time < end || respawn.IsInvulnerable) yield return null;
                // Reset the impact impulse and begin the dodge during the
                // windup. Camera-relative right is perpendicular to the shot.
                controller.enabled = false;
                motor.transform.position = stage;
                controller.enabled = true;
                motor.HardResetState();
                Physics.SyncTransforms();
                hits = respawn.KnockbackEventCountForDiagnostics;
                var windupStart = motor.transform.position;
                input.DebugSetMove(Vector2.right);
                end = Time.time + 3f;
                while (Vector3.ProjectOnPlane(motor.transform.position - windupStart, Vector3.up).magnitude < .3f
                    && Time.time < end) yield return null;
                target = controller.transform.TransformPoint(controller.center);
                var before = motor.transform.position;
                shot = Launch(target - flightDirection * 6.5f, target, motor);
                end = Time.time + 2f;
                while (shot != null && Time.time < end)
                {
                    input.DebugSetMove(Vector2.right);
                    yield return null;
                }
                float moved = Vector3.ProjectOnPlane(motor.transform.position - before, Vector3.up).magnitude;
                bool dodgeHit = respawn.KnockbackEventCountForDiagnostics > hits;
                bool resolved = shot == null;
                done(stationaryHit && resolved && !dodgeHit && moved > 1f,
                    $"Stationary hit={stationaryHit}, dodge hit={dodgeHit}, projectile resolved={resolved}, movement={moved:F2}m. Synthetic launch through production projectile.");
            }
            finally
            {
                input.DebugClear();
                if (shot != null) UnityEngine.Object.Destroy(shot);
                controller.enabled = false;
                motor.transform.position = originalPosition;
                controller.enabled = true;
                motor.HardResetState();
                if (floor != null) UnityEngine.Object.Destroy(floor);
            }
        }

        private static GameObject Launch(Vector3 start, Vector3 target, SplatMotor motor)
        {
            var go = new GameObject("Probe pencil projectile");
            go.transform.position = start;
            go.AddComponent<SphereCollider>().radius = .1f;
            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            var projectile = go.AddComponent<ScrapSpitProjectile>();
            float flight = Vector3.Distance(start, target) / 9f;
            projectile.LaunchVelocity((target - start) / flight +
                Vector3.up * (ScrapSpitProjectile.Gravity * flight * .5f), motor);
            return go;
        }
    }
}
#endif
