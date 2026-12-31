#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEditor;
using UnityEngine;

namespace SpaceAndCrafts.EditorTools
{
    /// <summary>Sampled support connectivity, not a substitute for controller traversal.</summary>
    public static class RainbowConnectedLandProbe
    {
        private const float Step = 5f;
        private const float TargetArea = 714000f;
        private const float East = 100f;
        private const float MaxStepHeight = 2.5f;

        [MenuItem("Space & Crafts/Measure Rainbow Connected Land")]
        public static void Measure()
        {
            if (!EditorApplication.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "RainbowWorld_Arrival")
            {
                Debug.LogWarning("[RainbowLandArea] Enter Play Mode in RainbowWorld_Arrival first.");
                return;
            }
            var motor = UnityEngine.Object.FindAnyObjectByType<SplatMotor>();
            var controller = motor != null ? motor.GetComponent<CharacterController>() : null;
            if (motor == null || controller == null || UnityEngine.Object.FindAnyObjectByType<RainbowExpanseTerrain>() == null)
            {
                Debug.LogWarning("[RainbowLandArea] Missing player or generated expanse.");
                return;
            }
            Physics.SyncTransforms();
            float minX = RainbowExpanseTerrain.MinX, minZ = RainbowExpanseTerrain.MinZ;
            int width = Mathf.FloorToInt((East - minX) / Step);
            int depth = Mathf.FloorToInt((RainbowExpanseTerrain.MaxZ - minZ) / Step);
            var heights = new float[width * depth];
            var valid = new bool[heights.Length];
            var overlap = new Collider[64];
            float slope = Mathf.Cos(controller.slopeLimit * Mathf.Deg2Rad);
            int supported = 0, clear = 0;
            for (int z = 0; z < depth; z++) for (int x = 0; x < width; x++)
            {
                int i = z * width + x;
                var origin = new Vector3(minX + (x + .5f) * Step, 160f, minZ + (z + .5f) * Step);
                if (!Physics.Raycast(origin, Vector3.down, out var hit, 250f, motor.GroundSupportMask, QueryTriggerInteraction.Ignore)
                    || hit.normal.y < slope) continue;
                supported++;
                var foot = hit.point + Vector3.up * (controller.radius + .12f);
                var head = hit.point + Vector3.up * Mathf.Max(controller.radius + .12f, controller.height - controller.radius);
                int count = Physics.OverlapCapsuleNonAlloc(foot, head, controller.radius * .85f, overlap,
                    ~0, QueryTriggerInteraction.Ignore);
                bool blocked = count == overlap.Length;
                for (int n = 0; n < count && !blocked; n++)
                {
                    var collider = overlap[n];
                    if (collider == null || collider == controller || collider.transform.IsChildOf(motor.transform) || collider == hit.collider) continue;
                    blocked = true;
                }
                if (blocked) continue;
                valid[i] = true; heights[i] = hit.point.y; clear++;
            }
            // Start at the nearest sampled cell to the actual player. A distant seed
            // would misrepresent disconnected terrain as reachable from the hub.
            int seed = -1; float best = float.PositiveInfinity;
            for (int i = 0; i < valid.Length; i++) if (valid[i])
            {
                var p = new Vector3(minX + (i % width + .5f) * Step, heights[i], minZ + (i / width + .5f) * Step);
                float d = (p - motor.transform.position).sqrMagnitude;
                if (d < best) { best = d; seed = i; }
            }
            if (seed < 0 || best > Step * Step * 4f)
            {
                Debug.LogWarning("[RainbowLandArea] No nearby supported seed; move Splat onto hub ground and retry.");
                return;
            }
            var seen = new bool[valid.Length];
            var queue = new Queue<int>(); queue.Enqueue(seed); seen[seed] = true;
            int connected = 0;
            void Visit(int from, int to)
            {
                if (seen[to] || !valid[to] || Mathf.Abs(heights[from] - heights[to]) > MaxStepHeight) return;
                seen[to] = true; queue.Enqueue(to);
            }
            while (queue.Count > 0)
            {
                int i = queue.Dequeue(); connected++;
                int x = i % width, z = i / width;
                if (x > 0) Visit(i, i - 1);
                if (x + 1 < width) Visit(i, i + 1);
                if (z > 0) Visit(i, i - width);
                if (z + 1 < depth) Visit(i, i + width);
            }
            float area = connected * Step * Step;
            Debug.Log($"[RainbowLandArea] Bounds x={minX}..{East}, z={minZ}..{RainbowExpanseTerrain.MaxZ}; grid={Step}m, "
                + $"supported={supported * Step * Step:F0}m², clear={clear * Step * Step:F0}m², connected={area:F0}m² "
                + $"({100f * area / TargetArea:F1}% of 714000m² target). Four-neighbor sampled estimate; "
                + $"slope={controller.slopeLimit:F0}°, height delta ≤{MaxStepHeight}m. No edge sweep or traversal proof.");
        }
    }
}
#endif
