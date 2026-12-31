#if UNITY_EDITOR
using System;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowHubConnectionProbe
    {
        private static readonly RaycastHit[] GroundHits = new RaycastHit[64];

        private static bool TryGround(float x, float z, out RaycastHit ground)
        {
            ground = default;
            int count = Physics.RaycastNonAlloc(new Vector3(x, 100f, z), Vector3.down,
                GroundHits, 150f, SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore);
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                var hit = GroundHits[i];
                if (hit.collider == null) continue;
                string name = hit.collider.name;
                if (name != "World1_OpenLandscape" && name != "RainbowHubLandConnection"
                    && !name.StartsWith("Rainbow meadow") && name != "West land approach") continue;
                if (!found || hit.distance < ground.distance) { ground = hit; found = true; }
            }
            return found;
        }

        public static void Run(Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { done(false, "Isolated session required."); return; }
            int samples = 0, failures = 0;
            string first = null;
            var details = new System.Text.StringBuilder();
            float[] lanes = { 0f, 15f, 31f, 47f, 62f };
            for (int route = 0; route < lanes.Length; route++)
            {
                float previousY = 0f;
                bool previousValid = false;
                for (int i = 0; i <= 62; i++)
                {
                    float t = i / 62f;
                    float x = Mathf.Lerp(-8f, -70f, t);
                    float z = lanes[route];
                    bool hitGround = TryGround(x, z, out var hit);
                    bool valid = hitGround && hit.normal.y >= .7f;
                    bool step = valid && previousValid && Mathf.Abs(hit.point.y - previousY) > .5f;
                    if (!valid || step)
                    {
                        failures++;
                        if (first == null) first = $"route {route}, ({x:F1},{z:F1}), ground={hitGround}, step={step}, normalY={(hitGround ? hit.normal.y : 0):F2}";
                        if (failures <= 15)
                            details.Append($" [x={x:F1},z={z:F1},prev={(previousValid ? previousY : float.NaN):F2}," +
                                $"y={(hitGround ? hit.point.y : float.NaN):F2},normal={(hitGround ? hit.normal.y : 0):F2}," +
                                $"collider={(hitGround && hit.collider != null ? hit.collider.name : "none")}," +
                                $"layer={(hitGround && hit.collider != null ? hit.collider.gameObject.layer : -1)}]");
                    }
                    samples++;
                    if (valid) previousY = hit.point.y;
                    previousValid = valid;
                }
            }
            done(failures == 0, $"Hub seam samples={samples}, failures={failures}, first={first ?? "none"}. Ground rays only; traversal untested.{details}");
        }
    }
}
#endif
