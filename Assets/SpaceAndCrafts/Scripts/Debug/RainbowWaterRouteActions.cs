#if UNITY_EDITOR
using System.Collections;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    /// <summary>Live-input actions for the Paperwind and Prism routes.</summary>
    public static class RainbowWaterRouteActions
    {
        public static IEnumerator Run(int route, SplatMotor motor, SplatInputReader input,
            Camera camera, RainbowExpanseQuests quests)
        {
            if ((route != 1 && route != 2) || motor == null || input == null || camera == null || quests == null)
                yield break;
            try
            {
                for (int step = quests.RouteStage(route); step < 3; step++)
                {
                    var station = quests.RouteStation(route, step);
                    if (station == null) yield break;
                    Vector3 point = station.transform.position;
                    bool fit = route == 1 ? step == 1 : step == 2;
                    bool water = route == 1 ? step == 0 : step < 2;
                    yield return Walk(motor, input, camera, point, .85f);
                    if (quests.RouteStage(route) == step && water)
                    {
                        float until = Time.time + 10f;
                        float nextShot = 0f;
                        while (quests.RouteStage(route) == step && Time.time < until)
                        {
                            // Aim through the normal orbit input path. Positive look Y pitches up.
                            Vector3 local = camera.transform.InverseTransformPoint(point + Vector3.up * .85f);
                            float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                            float pitch = Mathf.Atan2(local.y, Mathf.Sqrt(local.x * local.x + local.z * local.z)) * Mathf.Rad2Deg;
                            input.DebugSetLook(new Vector2(Mathf.Clamp(yaw / 25f, -1f, 1f),
                                Mathf.Clamp(pitch / 20f, -1f, 1f)));
                            if (Mathf.Abs(yaw) < 4f && Mathf.Abs(pitch) < 4f && Time.time >= nextShot)
                            {
                                input.DebugPulseWaterGun();
                                nextShot = Time.time + .4f;
                            }
                            yield return null;
                        }
                        input.DebugSetLook(Vector2.zero);
                    }
                    if (quests.RouteStage(route) == step && fit)
                    {
                        var interactor = motor.GetComponent<SplatInteractor>();
                        if (interactor == null || interactor.CurrentFocus != station) yield break;
                        input.DebugPulseInteract();
                        yield return null;
                        yield return null;
                        if (route == 1)
                        {
                            yield return Walk(motor, input, camera, point + Vector3.back * 4.6f, .65f);
                            yield return Walk(motor, input, camera, point + Vector3.forward * 4.3f, .65f);
                        }
                        else yield return Walk(motor, input, camera, point, .4f);
                    }
                    float deadline = Time.time + 3f;
                    while (quests.RouteStage(route) == step && Time.time < deadline) yield return null;
                    if (quests.RouteStage(route) == step) yield break;
                }
            }
            finally
            {
                input.DebugSetMove(Vector2.zero);
                input.DebugSetLook(Vector2.zero);
            }
        }

        private static IEnumerator Walk(SplatMotor motor, SplatInputReader input, Camera camera,
            Vector3 target, float tolerance)
        {
            float until = Time.time + 15f;
            while (Time.time < until)
            {
                Vector3 delta = Vector3.ProjectOnPlane(target - motor.transform.position, Vector3.up);
                if (delta.magnitude <= tolerance) break;
                Vector3 forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, forward);
                Vector3 dir = delta.normalized;
                input.DebugSetMove(new Vector2(Vector3.Dot(dir, right), Vector3.Dot(dir, forward)));
                yield return null;
            }
            input.DebugSetMove(Vector2.zero);
        }
    }
}
#endif
