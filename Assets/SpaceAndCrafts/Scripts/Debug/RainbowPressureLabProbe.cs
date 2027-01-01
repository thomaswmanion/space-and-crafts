#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowPressureLabProbe
    {
        private static bool IsActorCollider(Collider collider, RainbowPressureLab lab, SplatMotor motor)
        {
            return collider == null || collider.transform.IsChildOf(lab.transform)
                || collider.transform.IsChildOf(motor.transform);
        }

        private static bool CheckApproach(RainbowPressureLab lab, SplatMotor motor, out string report)
        {
            Vector3 origin = lab.transform.position;
            Vector3 previous = Vector3.zero;
            for (int i = 0; i <= 12; i++)
            {
                Vector3 point = origin + Vector3.back * Mathf.Lerp(7f, 1f, i / 12f);
                RaycastHit ground = default;
                float nearest = float.PositiveInfinity;
                foreach (var hit in Physics.RaycastAll(point + Vector3.up * 8f, Vector3.down, 20f,
                    SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
                {
                    if (IsActorCollider(hit.collider, lab, motor) || hit.distance >= nearest) continue;
                    ground = hit;
                    nearest = hit.distance;
                }
                if (float.IsPositiveInfinity(nearest) || ground.normal.y < .65f)
                { report = $"Approach lacks walkable ground at sample {i}: {point:F2}."; return false; }
                point = ground.point + Vector3.up * .85f;
                if (i > 0)
                {
                    Vector3 delta = point - previous;
                    foreach (var hit in Physics.SphereCastAll(previous, .32f, delta.normalized,
                        delta.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    {
                        if (IsActorCollider(hit.collider, lab, motor) || hit.normal.y >= .65f) continue;
                        report = $"Approach blocked by {hit.collider.name} at sample {i}."; return false;
                    }
                }
                previous = point;
            }
            report = "13 walkable approach samples with clear swept path.";
            return true;
        }

        private static bool CheckSightline(RainbowPressureLab lab, SplatMotor motor, Camera camera, out string report)
        {
            Vector3 delta = lab.InletPosition - camera.transform.position;
            foreach (var hit in Physics.RaycastAll(camera.transform.position, delta.normalized, delta.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (IsActorCollider(hit.collider, lab, motor)) continue;
                report = $"Camera-to-inlet sightline blocked by {hit.collider.name}.";
                return false;
            }
            report = "Camera-to-inlet collider sightline clear.";
            return true;
        }

        private static bool Stage(SplatMotor motor, Vector3 position)
        {
            var controller = motor.GetComponent<CharacterController>();
            if (controller == null || !Physics.Raycast(position + Vector3.up * 15f, Vector3.down,
                out var hit, 40f, SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)) return false;
            controller.enabled = false;
            position.y = hit.point.y + .15f;
            motor.transform.position = position;
            controller.enabled = true;
            motor.HardResetState();
            Physics.SyncTransforms();
            return true;
        }

        private static bool Aim(SplatInputReader input, Camera camera, Vector3 point)
        {
            var local = camera.transform.InverseTransformPoint(point);
            float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            float pitch = Mathf.Atan2(local.y, Mathf.Sqrt(local.x*local.x + local.z*local.z)) * Mathf.Rad2Deg;
            input.DebugSetLook(new Vector2(Mathf.Clamp(yaw/25f,-1f,1f), Mathf.Clamp(pitch/20f,-1f,1f)));
            return local.z > 0f && Mathf.Abs(yaw) < 2f && Mathf.Abs(pitch) < 2f;
        }

        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera, Action<bool,string> done)
        {
            var lab = UnityEngine.Object.FindAnyObjectByType<RainbowPressureLab>();
            var interactor = motor != null ? motor.GetComponent<SplatInteractor>() : null;
            var ability = motor != null ? motor.GetComponent<SplatAbilityController>() : null;
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || lab == null || lab.Stage != 0
                || motor == null || input == null || camera == null || interactor == null || ability == null)
            { done(false, "Fresh isolated lab and player required."); yield break; }
            if (!CheckApproach(lab, motor, out var approachReport))
            { done(false, approachReport); yield break; }
            int rate = Time.captureFramerate;
            Time.captureFramerate = 30;
            try
            {
                bool wrongRejected = false, selectionRecovery = false;
                for (int step = -1; step < 3; step++)
                {
                    int route = step < 0 ? 0 : lab.RequiredRoute;
                    var valve = lab.Valve(route);
                    if (valve == null || !Stage(motor, valve.transform.position + Vector3.back * .75f))
                    { done(false, "Valve staging failed."); yield break; }
                    input.DebugSetLook(Vector2.zero);
                    float until = Time.time + 5f;
                    while (interactor.CurrentFocus != valve && Time.time < until) yield return null;
                    if (interactor.CurrentFocus != valve) { done(false, "Valve focus failed."); yield break; }
                    input.DebugPulseInteract();
                    until = Time.time + 3f;
                    while (lab.Route != route && Time.time < until) yield return null;
                    yield return null;
                    if (lab.Route != route) { done(false, "Valve selection failed."); yield break; }
                    if (!Stage(motor, lab.transform.position + Vector3.back * 4f))
                    { done(false, "Inlet approach unavailable."); yield break; }
                    if (step == -1)
                    {
                        float settle = Time.time + .75f;
                        while (Time.time < settle) yield return null;
                        if (!CheckSightline(lab, motor, camera, out var sightReport))
                        { done(false, sightReport); yield break; }
                        approachReport += " " + sightReport;
                    }
                    int initialStage = lab.Stage;
                    float nextShot = 0f;
                    until = Time.time + 15f;
                    while (lab.Stage == initialStage && Time.time < until)
                    {
                        if (Aim(input, camera, lab.InletPosition) && Time.time >= nextShot)
                        {
                            input.DebugPulseWaterGun();
                            nextShot = Time.time + .7f;
                        }
                        if (step == 0 && !selectionRecovery && lab.Pressure > 0f)
                        {
                            float pressure = lab.Pressure;
                            lab.Select(route);
                            bool retained = Mathf.Approximately(lab.Pressure, pressure);
                            lab.Select((route + 1) % 3);
                            bool reset = lab.Pressure == 0f;
                            lab.Select(route);
                            selectionRecovery = retained && reset && lab.Route == route;
                            if (!selectionRecovery)
                            { done(false, "Pressure retention or route reset failed."); yield break; }
                        }
                        yield return null;
                        if (step < 0 && ability.LastWaterReactiveTargetTypeForDiagnostics == nameof(RainbowPressureLab)
                            && ability.LastWaterReceiveWaterShotAcceptedForDiagnostics)
                        {
                            wrongRejected = lab.Stage == 0 && lab.Pressure == 0f && lab.IsVenting;
                            break;
                        }
                    }
                    input.DebugClear();
                    if (step < 0 ? !wrongRejected : lab.Stage != step + 1)
                    { done(false, $"Step={step}, stage={lab.Stage}, pressure={lab.Pressure:F2}, target={ability.LastWaterReactiveTargetTypeForDiagnostics}."); yield break; }
                }
                var disk = PlayerProgressSave.Load();
                bool saved = disk.claimedWonderIds != null && disk.claimedWonderIds.Contains(RainbowPressureLab.RewardId);
                done(lab.IsComplete && saved && wrongRejected && selectionRecovery && lab.CalibratedMask == 7, $"{approachReport} Wrong route vented={wrongRejected}, selection recovery={selectionRecovery}, calibrated={lab.CalibratedMask}, stages={lab.Stage}, saved={saved}. Live interaction and water; positions staged.");
            }
            finally { input.DebugClear(); Time.captureFramerate = rate; }
        }
    }
}
#endif
