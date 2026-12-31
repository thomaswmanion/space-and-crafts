#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Gameplay;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    /// <summary>Checks steering convergence through the off-trail final approach.</summary>
    public static class RainbowOffTrailApproachProbe
    {
        public static IEnumerator Run(Action<bool, string> done)
        {
            Vector3 goal = Ground(-486f, 38f);
            Vector3[] starts = { Ground(-460f, 213f), Ground(-468f, 213f), Ground(-450f, 195f) };
            bool passed = true;
            string report = "";
            foreach (Vector3 start in starts)
            {
                Vector3 position = start;
                int steps = 0;
                float best = float.PositiveInfinity;
                for (; steps < 200; steps++)
                {
                    Vector3 delta = goal - position;
                    delta.y = 0;
                    float distance = delta.magnitude;
                    best = Mathf.Min(best, distance);
                    if (distance <= 4f) break;
                    bool guided = RainbowTrailNavigator.TryGetSteeringPoint(position, goal, out Vector3 next);
                    if (!guided) next = goal;
                    Vector3 step = next - position;
                    step.y = 0;
                    if (step.sqrMagnitude < .0001f) break;
                    position += Vector3.ClampMagnitude(step, 3f);
                    position.y = RainbowExpanseTerrain.HeightAt(position.x, position.z);
                }
                bool reached = new Vector2(position.x - goal.x, position.z - goal.z).magnitude <= 4f;
                passed &= reached;
                report += $" start ({start.x:F0},{start.z:F0}) reached={reached}, steps={steps}, best={best:F1}m;";
            }
            // Continue from the gathered Petal to the first summit vane.
            Vector3 onward = Ground(-486f, 38f);
            Vector3 summit = Ground(-1058f, 207f);
            int onwardSteps = 0;
            float closest = float.PositiveInfinity;
            for (; onwardSteps < 1500; onwardSteps++)
            {
                Vector3 delta = summit - onward;
                delta.y = 0;
                float distance = delta.magnitude;
                closest = Mathf.Min(closest, distance);
                if (distance <= 4f) break;
                bool guided = RainbowTrailNavigator.TryGetSteeringPoint(onward, summit, out Vector3 next);
                if (!guided) next = summit;
                Vector3 step = next - onward;
                step.y = 0;
                if (step.sqrMagnitude < .0001f) break;
                onward += Vector3.ClampMagnitude(step, 3f);
                onward.y = RainbowExpanseTerrain.HeightAt(onward.x, onward.z);
            }
            bool onwardReached = new Vector2(onward.x - summit.x, onward.z - summit.z).magnitude <= 4f;
            passed &= onwardReached;
            report += $" Petal to summit reached={onwardReached}, steps={onwardSteps}, best={closest:F1}m;";
            done(passed, "Off-trail steering simulation:" + report + " No motor or collision simulation.");
            yield return null;
        }

        private static Vector3 Ground(float x, float z)
            => new Vector3(x, RainbowExpanseTerrain.HeightAt(x, z), z);
    }
}
#endif
