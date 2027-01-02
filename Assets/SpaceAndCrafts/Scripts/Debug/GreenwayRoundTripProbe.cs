#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class GreenwayRoundTripProbe
    {
        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera, Action<bool, string> done)
        {
            var survey = UnityEngine.Object.FindAnyObjectByType<RainbowGreenwayWindSurvey>();
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || motor == null || input == null
                || camera == null || survey == null || survey.SampleMask != 0 || survey.IsComplete)
            { done(false, "Fresh isolated survey required."); yield break; }
            var cc = motor.GetComponent<CharacterController>();
            if (cc == null) { done(false, "Missing controller."); yield break; }
            var start = RainbowSpoolGreenwayLand.Point(0f);
            if (Physics.Raycast(start + Vector3.up * 20f, Vector3.down, out var hit, 45f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)) start.y = hit.point.y + .18f;
            cc.enabled = false;
            motor.transform.position = start;
            cc.enabled = true;
            motor.HardResetState();
            Physics.SyncTransforms();
            GameEvents.RaiseBuildCompleted("craft_pinwheel_boost");
            try
            {
                // Follow both branch legs and the main path with normal movement input.
                Vector3[] stops = {
                    RainbowSpoolGreenwayLand.Point(.12f), RainbowSpoolGreenwayLand.Point(.4f),
                    RainbowSpoolGreenwayLand.Point(.8f, true), RainbowSpoolGreenwayLand.Point(.4f, true),
                    RainbowSpoolGreenwayLand.Point(.5f, true),
                    RainbowSpoolGreenwayLand.Point(0f, true), survey.Site(0).transform.position - Vector3.forward * 2.5f,
                    RainbowSpoolGreenwayLand.Point(.55f), survey.Site(1).transform.position - Vector3.forward * 2.5f
                };
                foreach (var target in stops)
                {
                    float deadline = Time.time + 60f;
                    while (Vector3.ProjectOnPlane(target - motor.transform.position, Vector3.up).magnitude > 1.7f && Time.time < deadline)
                    {
                        var dir = Vector3.ProjectOnPlane(target - motor.transform.position, Vector3.up).normalized;
                        var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                        input.DebugSetMove(new Vector2(Vector3.Dot(dir, Vector3.Cross(Vector3.up, forward)), Vector3.Dot(dir, forward)));
                        yield return null;
                    }
                    input.DebugSetMove(Vector2.zero);
                    if (Vector3.ProjectOnPlane(target - motor.transform.position, Vector3.up).magnitude > 1.7f)
                    { done(false, "Walk stalled near " + target); yield break; }
                    if ((target - RainbowSpoolGreenwayLand.Point(.5f, true)).sqrMagnitude < .01f)
                    {
                        var bench = UnityEngine.Object.FindAnyObjectByType<RainbowGreenwayRestStop>();
                        var table = UnityEngine.Object.FindAnyObjectByType<RainbowCombinationTable>();
                        if (bench == null || table == null) { done(false, "Missing field workbench."); yield break; }
                        bench.Interact(motor.gameObject);
                        if (!table.IsOpen) { done(false, "Field workbench did not open."); yield break; }
                        var close = typeof(RainbowCombinationTable).GetMethod("Close",
                            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                        if (close == null) { done(false, "Field table close unavailable."); yield break; }
                        close.Invoke(table, new object[] { null });
                        yield return null;
                        if (table.IsOpen) { done(false, "Field workbench did not close."); yield break; }
                    }
                    if ((target - stops[6]).sqrMagnitude < .01f)
                    {
                        float aimDeadline = Time.time + 12f, nextShot = 0f;
                        while ((survey.SampleMask & 1) == 0 && Time.time < aimDeadline)
                        {
                            var local = camera.transform.InverseTransformPoint(survey.Site(0).transform.position + Vector3.up * .85f);
                            float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                            float pitch = Mathf.Atan2(local.y, Mathf.Sqrt(local.x * local.x + local.z * local.z)) * Mathf.Rad2Deg;
                            input.DebugSetLook(new Vector2(Mathf.Clamp(yaw / 25f, -1f, 1f), Mathf.Clamp(pitch / 20f, -1f, 1f)));
                            if (Mathf.Abs(yaw) < 4f && Mathf.Abs(pitch) < 4f && Time.time >= nextShot)
                            { input.DebugPulseWaterGun(); nextShot = Time.time + .4f; }
                            yield return null;
                        }
                        input.DebugSetLook(Vector2.zero);
                        if ((survey.SampleMask & 1) == 0) { done(false, "Water sampling failed."); yield break; }
                    }
                }
                var pin = survey.Site(1);
                pin.Interact(motor.gameObject);
                float boostDeadline = Time.time + 8f;
                while ((survey.SampleMask & 2) == 0 && Time.time < boostDeadline)
                {
                    var dir = Vector3.ProjectOnPlane(pin.transform.position + Vector3.forward * .5f - motor.transform.position, Vector3.up).normalized;
                    var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                    input.DebugSetMove(new Vector2(Vector3.Dot(dir, Vector3.Cross(Vector3.up, forward)), Vector3.Dot(dir, forward)));
                    yield return null;
                }
                input.DebugSetMove(Vector2.zero);
                if (survey.SampleMask != 3) { done(false, "Pinwheel activation failed."); yield break; }
                var report = survey.Site(2);
                float returnDeadline = Time.time + 90f;
                while (Vector3.ProjectOnPlane(report.transform.position - motor.transform.position, Vector3.up).magnitude > 2f && Time.time < returnDeadline)
                {
                    var dir = Vector3.ProjectOnPlane(report.transform.position - motor.transform.position, Vector3.up).normalized;
                    var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                    input.DebugSetMove(new Vector2(Vector3.Dot(dir, Vector3.Cross(Vector3.up, forward)), Vector3.Dot(dir, forward)));
                    yield return null;
                }
                input.DebugSetMove(Vector2.zero);
                if (Vector3.ProjectOnPlane(report.transform.position - motor.transform.position, Vector3.up).magnitude > 2f)
                { done(false, "Return walk stalled."); yield break; }
                report.Interact(motor.gameObject);
                yield return null;
                var saved = PlayerProgressSave.Load();
                bool claimed = saved.claimedWonderIds != null && saved.claimedWonderIds.Contains(RainbowGreenwayWindSurvey.RewardId);
                done(survey.IsComplete && claimed, $"Continuous walk and report: complete={survey.IsComplete}, disk claim={claimed}. Invention unlocked by event; interactions invoked at range.");
            }
            finally { input.DebugClear(); }
        }
    }
}
#endif
