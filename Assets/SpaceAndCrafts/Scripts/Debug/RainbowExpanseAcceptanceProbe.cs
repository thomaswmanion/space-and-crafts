#if UNITY_EDITOR
using System.Collections.Generic;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    /// <summary>Samples actual terrain colliders and flood-fills from the hub entrance.</summary>
    public static class RainbowExpanseAcceptanceProbe
    {
        public static bool Run(out string report)
        {
            var terrain = Object.FindAnyObjectByType<RainbowExpanseTerrain>();
            if (terrain == null) { report = "Terrain missing."; return false; }
            Physics.SyncTransforms();
            const float step = 25f;
            const int nx = 44, nz = 36;
            var valid = new bool[nx, nz];
            var heights = new float[nx, nz];
            int samples = 0;
            for (int x = 0; x < nx; x++)
            for (int z = 0; z < nz; z++)
            {
                float cx = RainbowExpanseTerrain.MinX + (x + .5f) * step;
                float cz = RainbowExpanseTerrain.MinZ + (z + .5f) * step;
                bool good = true;
                for (int k = 0; k < 5; k++)
                {
                    float dx = k == 0 ? 0 : (k <= 2 ? -12f : 12f);
                    float dz = k == 0 ? 0 : (k == 1 || k == 3 ? -12f : 12f);
                    bool found = false;
                    foreach (var hit in Physics.RaycastAll(new Vector3(cx+dx, 60f, cz+dz),
                                 Vector3.down, 90f, SplatMotor.DefaultWalkableGroundMask,
                                 QueryTriggerInteraction.Ignore))
                    {
                        if (!hit.collider.transform.IsChildOf(terrain.transform) || hit.normal.y < .75f) continue;
                        if (k == 0) heights[x,z] = hit.point.y;
                        found = true; samples++; break;
                    }
                    if (!found) { good = false; break; }
                }
                valid[x,z] = good;
            }
            var seen = new bool[nx, nz];
            var queue = new Queue<Vector2Int>();
            // The outermost cell straddles the steep natural boundary. The
            // entrance itself is checked separately with a motor-driven walk.
            if (valid[nx-2,18]) { seen[nx-2,18] = true; queue.Enqueue(new Vector2Int(nx-2,18)); }
            int connected = 0;
            var dirs = new[] { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down };
            while (queue.Count > 0)
            {
                var p = queue.Dequeue(); connected++;
                foreach (var d in dirs)
                {
                    var q = p+d;
                    if (q.x < 0 || q.x >= nx || q.y < 0 || q.y >= nz || seen[q.x,q.y]
                        || !valid[q.x,q.y] || Mathf.Abs(heights[p.x,p.y]-heights[q.x,q.y]) > 12f) continue;
                    seen[q.x,q.y] = true; queue.Enqueue(q);
                }
            }
            float area = connected * step * step;
            report = $"Connected sampled ground={area:F0} m² ({area/7140f:F1} fields), cells={connected}, collider samples={samples}. Grid estimate excludes detailed obstacles.";
            return area >= 714000f;
        }
    }
}
#endif
