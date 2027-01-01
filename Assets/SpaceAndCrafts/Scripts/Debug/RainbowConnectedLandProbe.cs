#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    /// <summary>Estimates walkable land using the live terrain and player capsule.</summary>
    public static class RainbowConnectedLandProbe
    {
        private const float Step = 10f;
        private static readonly Collider[] Overlaps = new Collider[128];
        private static readonly RaycastHit[] Hits = new RaycastHit[128];

        public static IEnumerator Run(Action<bool, string> done)
        {
            if (!Application.isPlaying || !PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                done(false, "Isolated Play Mode required.");
                yield break;
            }
            var terrain = UnityEngine.Object.FindAnyObjectByType<RainbowExpanseTerrain>();
            var motor = UnityEngine.Object.FindAnyObjectByType<SplatMotor>();
            var capsule = motor != null ? motor.GetComponent<CharacterController>() : null;
            if (terrain == null || capsule == null)
            {
                done(false, "Terrain or player capsule missing.");
                yield break;
            }
            Physics.SyncTransforms();
            int nx = Mathf.RoundToInt((RainbowExpanseTerrain.MaxX - RainbowExpanseTerrain.MinX) / Step);
            int nz = Mathf.RoundToInt((RainbowExpanseTerrain.MaxZ - RainbowExpanseTerrain.MinZ) / Step);
            var valid = new bool[nx, nz];
            var points = new Vector3[nx, nz];
            float radius = Mathf.Max(.1f, capsule.radius);
            float height = Mathf.Max(radius * 2f, capsule.height);
            float minNormal = Mathf.Cos(Mathf.Min(45f, capsule.slopeLimit) * Mathf.Deg2Rad);
            bool Ignore(Collider c) => c == null || c.transform.IsChildOf(terrain.transform)
                || c.transform.IsChildOf(motor.transform);

            bool Ground(Vector3 p, out Vector3 ground)
            {
                ground = default;
                var origin = new Vector3(p.x, RainbowExpanseTerrain.HeightAt(p.x, p.z) + 12f, p.z);
                int count = Physics.RaycastNonAlloc(origin, Vector3.down, Hits, 30f,
                    motor.GroundSupportMask, QueryTriggerInteraction.Ignore);
                RaycastHit[] results = Hits;
                if (count == Hits.Length) { results = Physics.RaycastAll(origin, Vector3.down, 30f,
                    motor.GroundSupportMask, QueryTriggerInteraction.Ignore); count = results.Length; }
                float nearest = float.PositiveInfinity;
                for (int i = 0; i < count; i++)
                {
                    var hit = results[i];
                    if (hit.collider == null || !hit.collider.transform.IsChildOf(terrain.transform)
                        || hit.normal.y < minNormal || hit.distance >= nearest) continue;
                    nearest = hit.distance;
                    ground = hit.point;
                }
                return !float.IsPositiveInfinity(nearest);
            }

            void Ends(Vector3 p, out Vector3 bottom, out Vector3 top)
            {
                bottom = p + Vector3.up * (radius + .12f);
                top = p + Vector3.up * (height - radius + .12f);
            }
            bool Clear(Vector3 p)
            {
                Ends(p, out var bottom, out var top);
                int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, Overlaps, ~0,
                    QueryTriggerInteraction.Ignore);
                Collider[] results = Overlaps;
                if (count == Overlaps.Length) { results = Physics.OverlapCapsule(bottom, top, radius, ~0,
                    QueryTriggerInteraction.Ignore); count = results.Length; }
                for (int i = 0; i < count; i++) if (!Ignore(results[i])) return false;
                return true;
            }
            bool Sweep(Vector3 a, Vector3 b)
            {
                var delta = b - a;
                if (delta.sqrMagnitude < .0001f) return true;
                Ends(a, out var bottom, out var top);
                int count = Physics.CapsuleCastNonAlloc(bottom, top, radius, delta.normalized, Hits,
                    delta.magnitude, ~0, QueryTriggerInteraction.Ignore);
                RaycastHit[] results = Hits;
                if (count == Hits.Length) { results = Physics.CapsuleCastAll(bottom, top, radius,
                    delta.normalized, delta.magnitude, ~0, QueryTriggerInteraction.Ignore); count = results.Length; }
                for (int i = 0; i < count; i++) if (!Ignore(results[i].collider)) return false;
                return true;
            }
            bool Connected(Vector3 a, Vector3 b)
            {
                var last = a;
                for (int s = 1; s <= 4; s++)
                {
                    if (!Ground(Vector3.Lerp(a, b, s / 4f), out var p) || !Clear(p)
                        || Mathf.Abs(p.y - last.y) > 5f || !Sweep(last, p)) return false;
                    last = p;
                }
                return true;
            }

            for (int x = 0; x < nx; x++)
            for (int z = 0; z < nz; z++)
            {
                var p = new Vector3(RainbowExpanseTerrain.MinX + (x + .5f) * Step, 0,
                    RainbowExpanseTerrain.MinZ + (z + .5f) * Step);
                valid[x, z] = Ground(p, out points[x, z]) && Clear(points[x, z]);
                if ((x * nz + z) % 100 == 99) yield return null;
            }

            var seen = new bool[nx, nz];
            var queue = new Queue<Vector2Int>();
            var entrance = new Vector3(-52f, 0, 31f);
            if (Ground(entrance, out var entry))
            {
                float best = float.PositiveInfinity;
                var seed = new Vector2Int(-1, -1);
                for (int x = nx - 5; x < nx; x++)
                for (int z = 0; z < nz; z++)
                {
                    if (!valid[x, z]) continue;
                    float distance = Vector3.Distance(entry, points[x, z]);
                    if (distance < best && Connected(entry, points[x, z]))
                    { best = distance; seed = new Vector2Int(x, z); }
                }
                if (seed.x >= 0) { seen[seed.x, seed.y] = true; queue.Enqueue(seed); }
            }
            int connected = 0, edges = 0;
            var directions = new[] { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down };
            while (queue.Count > 0)
            {
                var p = queue.Dequeue(); connected++;
                foreach (var d in directions)
                {
                    var q = p + d;
                    if (q.x < 0 || q.x >= nx || q.y < 0 || q.y >= nz || seen[q.x, q.y]
                        || !valid[q.x, q.y] || !Connected(points[p.x, p.y], points[q.x, q.y])) continue;
                    seen[q.x, q.y] = true; queue.Enqueue(q);
                }
                if (++edges % 40 == 0) yield return null;
            }
            float area = connected * Step * Step;
            done(area >= 714000f, $"Capsule-clear connected grid estimate={area:F0} m² "
                + $"({area / 7140f:F1} fields), cells={connected}/{nx * nz}, spacing={Step}m. "
                + "Swept capsule and 2.5m support samples; narrow obstacles between samples and activity density remain unmeasured.");
        }
    }
}
#endif
