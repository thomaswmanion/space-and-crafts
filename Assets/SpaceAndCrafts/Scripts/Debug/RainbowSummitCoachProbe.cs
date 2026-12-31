#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.UI;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.Core;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowSummitCoachProbe
    {
        // Optional read-only integration check at the player's current pose.
        // No teleport or save mutations are needed.
        // Only for an isolated editor session. Disable player colliders while
        // staging so checkpoint and interaction triggers cannot be entered.
        public static IEnumerator RunNear(Action<bool, string> done)
        {
            if (!Application.isPlaying || !PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                done(false, "Staged coach check requires isolated Play Mode.");
                yield break;
            }
            var coach = UnityEngine.Object.FindAnyObjectByType<ArrivalObjectiveCoach>();
            var survey = UnityEngine.Object.FindAnyObjectByType<RainbowSummitWindSurvey>();
            var motor = UnityEngine.Object.FindAnyObjectByType<SplatMotor>();
            if (coach == null || survey == null || motor == null || survey.IsComplete)
            {
                done(false, "Staged coach check requires an incomplete survey, coach and motor.");
                yield break;
            }
            var position = motor.transform.position;
            var rotation = motor.transform.rotation;
            bool motorEnabled = motor.enabled;
            var colliders = motor.GetComponentsInChildren<Collider>(true);
            var enabled = new bool[colliders.Length];
            for (int i = 0; i < colliders.Length; i++)
            {
                enabled[i] = colliders[i].enabled;
                colliders[i].enabled = false;
            }
            try
            {
                motor.enabled = false;
                motor.transform.position = survey.Target + Vector3.right * 20f;
                float until = Time.realtimeSinceStartup + 2f;
                string expected = ArrivalObjectiveCoach.SummitGoalCopy(motor.transform.position, survey.Target, survey.Progress);
                while (Time.realtimeSinceStartup < until && coach.GoalCopyForDiagnostics != expected)
                    yield return null;
                bool ok = expected != null && coach.GoalCopyForDiagnostics == expected;
                done(ok, $"Staged summit goal matches={ok}; actual={coach.GoalCopyForDiagnostics}. Goal text only.");
            }
            finally
            {
                motor.transform.SetPositionAndRotation(position, rotation);
                for (int i = 0; i < colliders.Length; i++)
                    if (colliders[i] != null) colliders[i].enabled = enabled[i];
                motor.enabled = motorEnabled;
            }
        }

        public static IEnumerator RunLive(Action<bool, string> done)
        {
            var coach = UnityEngine.Object.FindAnyObjectByType<ArrivalObjectiveCoach>();
            var survey = UnityEngine.Object.FindAnyObjectByType<RainbowSummitWindSurvey>();
            var motor = UnityEngine.Object.FindAnyObjectByType<SplatMotor>();
            if (coach == null || survey == null || motor == null)
            {
                done(false, "Live summit coach check requires coach, survey and motor.");
                yield break;
            }
            float until = Time.realtimeSinceStartup + 2f;
            string expected = null, actual = "";
            do
            {
                expected = ArrivalObjectiveCoach.SummitGoalCopy(motor.transform.position, survey.Target, survey.Progress);
                actual = coach.GoalCopyForDiagnostics;
                if (expected != null ? actual == expected : !actual.StartsWith("Summit Wind Survey")) break;
                yield return null;
            } while (Time.realtimeSinceStartup < until);
            bool ok = expected != null ? actual == expected : !actual.StartsWith("Summit Wind Survey");
            done(ok, $"Live coach: expected={expected ?? "(other goal)"}, actual={actual}. Current pose only.");
        }

        public static IEnumerator Run(Action<bool, string> done)
        {
            var target = new Vector3(-1058f, 7f, 207f);
            var near = ArrivalObjectiveCoach.SummitGoalCopy(target + Vector3.right * 20f, target, 1);
            var far = ArrivalObjectiveCoach.SummitGoalCopy(target + Vector3.right * 80f, target, 1);
            var complete = ArrivalObjectiveCoach.SummitGoalCopy(target, target, 3);
            var vertical = ArrivalObjectiveCoach.SummitGoalCopy(target + Vector3.up * 100f, target, 0);
            bool ok = !string.IsNullOrEmpty(near) && near.Contains("1/3")
                && string.IsNullOrEmpty(far) && string.IsNullOrEmpty(complete)
                && !string.IsNullOrEmpty(vertical);
            done(ok, $"Summit coach selector: near={near}, far suppressed={string.IsNullOrEmpty(far)}, "
                + $"complete suppressed={string.IsNullOrEmpty(complete)}, horizontal range={ !string.IsNullOrEmpty(vertical)}. UI rendering not tested.");
            yield return null;
        }
    }
}
#endif
