#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    /// <summary>Conservative grid estimate of connected ground with player clearance.</summary>
    public static class RainbowWalkableAreaProbe
    {
        public static IEnumerator Run(SplatMotor player, Action<float, string> finished)
        {
            var terrain = UnityEngine.Object.FindAnyObjectByType<RainbowExpanseTerrain>();
            var controller = player != null ? player.GetComponent<CharacterController>() : null;
            if (terrain == null || controller == null)
            { finished?.Invoke(0f, "Terrain or player controller missing."); yield break; }
            Physics.SyncTransforms();
            const float step = 10f;
            const int nx = 110, nz = 90;
            float radius = Mathf.Max(.1f, controller.radius * Mathf.Abs(player.transform.lossyScale.x));
            float height = Mathf.Max(radius * 2f, controller.height * Mathf.Abs(player.transform.lossyScale.y));
            var valid = new bool[nx,nz];
            var points = new Vector3[nx,nz];
            int work = 0;
            for (int x = 0; x < nx; x++)
            for (int z = 0; z < nz; z++)
            {
                var origin = new Vector3(RainbowExpanseTerrain.MinX + (x+.5f)*step, 90f,
                    RainbowExpanseTerrain.MinZ + (z+.5f)*step);
                foreach (var hit in Physics.RaycastAll(origin, Vector3.down, 120f,
                             player.GroundSupportMask, QueryTriggerInteraction.Ignore))
                {
                    if (!hit.collider.transform.IsChildOf(terrain.transform) || hit.normal.y < .8f) continue;
                    points[x,z] = hit.point;
                    valid[x,z] = Clear(hit.point, radius, height, player.transform, false, Vector3.zero);
                    break;
                }
                if (++work % 64 == 0) yield return null;
            }
            var seen = new bool[nx,nz];
            var queue = new Queue<Vector2Int>();
            // Closest viable grid center to the entrance; the connector is walked separately.
            var entrance = new Vector3(RainbowExpanseTerrain.MaxX, 0, 31f);
            var seed = new Vector2Int(-1,-1);
            float nearest = float.MaxValue;
            for (int x = 0; x < nx; x++)
            for (int z = 0; z < nz; z++)
            {
                if (!valid[x,z]) continue;
                var d = points[x,z] - entrance; d.y = 0;
                if (d.sqrMagnitude < nearest) { nearest = d.sqrMagnitude; seed = new Vector2Int(x,z); }
            }
            if (seed.x >= 0 && nearest < 20f*20f)
            { seen[seed.x,seed.y] = true; queue.Enqueue(seed); }
            var dirs = new[] { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down };
            int connected = 0;
            while (queue.Count > 0)
            {
                var p = queue.Dequeue(); connected++;
                foreach (var d in dirs)
                {
                    var q = p+d;
                    if (q.x < 0 || q.x >= nx || q.y < 0 || q.y >= nz || seen[q.x,q.y] || !valid[q.x,q.y]) continue;
                    var a = points[p.x,p.y]; var b = points[q.x,q.y];
                    if (Mathf.Abs(a.y-b.y) > step*.6f) continue;
                    var delta = b-a;
                    if (!Clear(a, radius, height, player.transform, true, delta)) continue;
                    seen[q.x,q.y] = true; queue.Enqueue(q);
                }
                if (++work % 64 == 0) yield return null;
            }
            float area = connected * step * step;
            finished?.Invoke(area, $"Connected clearance estimate {area:F0} m² ({area/7140f:F1} fields), {connected} cells. " +
                "10 m grid and straight capsule sweeps; excludes fine obstacles between samples, curved routes, and actual motor traversal.");
        }

        private static bool Clear(Vector3 ground, float radius, float height, Transform player,
            bool sweep, Vector3 delta)
        {
            // Raise the capsule slightly to avoid treating the supporting floor as an obstacle.
            var bottom = ground + Vector3.up * (radius + .18f);
            var top = ground + Vector3.up * Mathf.Max(radius + .18f, height - radius + .18f);
            foreach (var collider in Physics.OverlapCapsule(bottom, top, radius, Physics.DefaultRaycastLayers,
                         QueryTriggerInteraction.Ignore))
                if (!collider.transform.IsChildOf(player)) return false;
            if (!sweep || delta.sqrMagnitude < .001f) return true;
            foreach (var hit in Physics.CapsuleCastAll(bottom, top, radius, delta.normalized, delta.magnitude,
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (!hit.collider.transform.IsChildOf(player)) return false;
            return true;
        }
    }
}
#endif
