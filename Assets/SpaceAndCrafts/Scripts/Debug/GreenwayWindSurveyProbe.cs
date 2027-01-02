#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class GreenwayWindSurveyProbe
    {
        private static void Stage(SplatMotor motor, Vector3 point)
        {
            if (Physics.Raycast(point + Vector3.up * 20f, Vector3.down, out var hit, 45f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
                point.y = hit.point.y + .18f;
            var controller = motor.GetComponent<CharacterController>();
            controller.enabled = false;
            motor.transform.position = point;
            controller.enabled = true;
            motor.HardResetState();
            Physics.SyncTransforms();
        }

        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera, Action<bool, string> done)
        {
            var survey = UnityEngine.Object.FindAnyObjectByType<RainbowGreenwayWindSurvey>();
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || survey == null || motor == null
                || input == null || camera == null || motor.GetComponent<CharacterController>() == null
                || survey.SampleMask != 0 || survey.IsComplete)
            { done(false, "Fresh isolated survey and player required."); yield break; }
            try
            {
                for (int i = 1; i >= 0; i--)
                {
                    var site = survey.Site(i);
                    if (site == null) { done(false, "Missing wind station."); yield break; }
                    if (i == 0)
                    {
                        // Walk the main greenway continuously between the two stations.
                        float[] stops = { .65f, .55f, .45f, .38f };
                        foreach (float t in stops)
                        {
                            Vector3 target = RainbowSpoolGreenwayLand.Point(t);
                            float walkDeadline = Time.time + 30f;
                            while (Vector3.ProjectOnPlane(target - motor.transform.position, Vector3.up).magnitude > 2f
                                && Time.time < walkDeadline)
                            {
                                var dir = Vector3.ProjectOnPlane(target - motor.transform.position, Vector3.up).normalized;
                                var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                                input.DebugSetMove(new Vector2(Vector3.Dot(dir, Vector3.Cross(Vector3.up, forward)), Vector3.Dot(dir, forward)));
                                yield return null;
                            }
                            input.DebugSetMove(Vector2.zero);
                            if (Vector3.ProjectOnPlane(target - motor.transform.position, Vector3.up).magnitude > 2f)
                            { done(false, "Continuous greenway walk stalled at " + t); yield break; }
                        }
                        Stage(motor, site.transform.position + Vector3.back * 3f);
                    }
                    else
                    {
                        GameEvents.RaiseBuildCompleted("craft_pinwheel_boost");
                        Stage(motor, site.transform.position + Vector3.back * 3f);
                        site.Interact(motor.gameObject);
                        yield return null;
                        Stage(motor, site.transform.position + Vector3.forward * .5f);
                        float fitDeadline = Time.time + 5f;
                        while ((survey.SampleMask & 2) == 0 && Time.time < fitDeadline) yield return null;
                        if ((survey.SampleMask & 2) == 0)
                        { done(false, "Fitted pinwheel did not activate."); yield break; }
                    }
                    if (i == 1) continue;
                    float deadline = Time.time + 10f, nextShot = 0f;
                    while ((survey.SampleMask & (1 << i)) == 0 && Time.time < deadline)
                    {
                        var local = camera.transform.InverseTransformPoint(site.transform.position + Vector3.up * .85f);
                        float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                        float pitch = Mathf.Atan2(local.y, Mathf.Sqrt(local.x * local.x + local.z * local.z)) * Mathf.Rad2Deg;
                        input.DebugSetLook(new Vector2(Mathf.Clamp(yaw / 25f, -1f, 1f), Mathf.Clamp(pitch / 20f, -1f, 1f)));
                        if (Mathf.Abs(yaw) < 4f && Mathf.Abs(pitch) < 4f && Time.time >= nextShot)
                        { input.DebugPulseWaterGun(); nextShot = Time.time + .4f; }
                        yield return null;
                    }
                    input.DebugSetLook(Vector2.zero);
                    if ((survey.SampleMask & (1 << i)) == 0)
                    { done(false, "Aimed water failed at wind station " + i); yield break; }
                }
                var report = survey.Site(2);
                if (report == null) { done(false, "Missing report."); yield break; }
                Stage(motor, report.transform.position + Vector3.back * 1.5f);
                yield return null;
                report.Interact(motor.gameObject);
                yield return null;
                var saved = PlayerProgressSave.Load();
                bool claimed = saved.claimedWonderIds != null && saved.claimedWonderIds.Contains(RainbowGreenwayWindSurvey.RewardId);
                done(survey.SampleMask == 3 && survey.IsComplete && claimed,
                    $"Fitted pinwheel, aimed water and staged return report: mask={survey.SampleMask}, complete={survey.IsComplete}, disk claim={claimed}. Initial approach staged; interstation walk continuous.");
            }
            finally { input.DebugClear(); }
        }
    }
}
#endif
