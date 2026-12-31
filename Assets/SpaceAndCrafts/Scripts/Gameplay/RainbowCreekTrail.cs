using System.Collections.Generic;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Optional ground markings leading from the regional trail to Creekside.</summary>
    public sealed class RainbowCreekTrail : MonoBehaviour
    {
        private static Vector2 start;
        private static bool initialized;
        private static readonly Vector2 End = new(-484.3f, 81.3f);
        private Mesh mesh;
        private Material material;

        public static Vector2 TrailPoint(float t)
        {
            if (!initialized)
            {
                float best = float.MaxValue;
                for (int i = 0; i <= 100; i++)
                {
                    for (int route = 0; route < RainbowExpanseWayfinding.TrailCount; route++)
                    {
                        var p = RainbowExpanseWayfinding.TrailPoint(route, i / 100f);
                    float distance = (p - End).sqrMagnitude;
                    if (distance < best) { best = distance; start = p; }
                    }
                }
                initialized = true;
            }
            var control = (start + End) * .5f + new Vector2(0f, -6f);
            t = Mathf.Clamp01(t);
            return Vector2.Lerp(Vector2.Lerp(start, control, t), Vector2.Lerp(control, End, t), t);
        }

        public static bool TryGround(Vector2 p, out Vector3 point)
        {
            point = default;
            if (!RainbowExpanseTerrain.Contains(p.x, p.y)) return false;
            if (!Physics.Raycast(new Vector3(p.x, 80f, p.y), Vector3.down, out var hit,
                100f, 1 << 0, QueryTriggerInteraction.Ignore) || hit.normal.y < .72f) return false;
            point = hit.point;
            return true;
        }

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowCreekTrail") != null) return;
            var go = new GameObject("RainbowCreekTrail");
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            go.AddComponent<RainbowCreekTrail>().Build();
        }

        private void Build()
        {
            var shader = Resources.Load<Shader>("Rendering/RainbowExpanseGround");
            if (shader == null) return;
            material = new Material(shader) { name = "Creekside trail paint" };
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            float length = (TrailPoint(1) - TrailPoint(0)).magnitude;
            int count = Mathf.CeilToInt(length / 7f);
            var mint = new Color(.26f, .84f, .69f);
            var gold = new Color(1f, .72f, .25f);
            for (int i = 1; i < count; i++)
            {
                float t = i / (float)count;
                var p = TrailPoint(t);
                var dir = (TrailPoint(t + .01f) - TrailPoint(t - .01f)).normalized;
                var side = new Vector2(-dir.y, dir.x);
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    var a = p + side * (sign * .75f) - dir * .45f;
                    var b = p + dir * .22f;
                    AddStroke(a, b, .15f, i % 3 == 0 ? gold : mint, vertices, colors, triangles);
                }
            }
            if (vertices.Count == 0) return;
            mesh = new Mesh { name = "Creekside ground marks" };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static void AddStroke(Vector2 a, Vector2 b, float width, Color color,
            List<Vector3> vertices, List<Color> colors, List<int> triangles)
        {
            var dir = (b - a).normalized;
            var side = new Vector2(-dir.y, dir.x) * width;
            var corners = new[] { a - side, a + side, b + side, b - side };
            var points = new Vector3[4];
            for (int i = 0; i < 4; i++)
            {
                if (!TryGround(corners[i], out points[i])) return;
                points[i].y += .10f;
            }
            int n = vertices.Count;
            vertices.AddRange(points);
            for (int i = 0; i < 4; i++) colors.Add(color);
            triangles.Add(n); triangles.Add(n + 1); triangles.Add(n + 2);
            triangles.Add(n); triangles.Add(n + 2); triangles.Add(n + 3);
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (material != null) Destroy(material);
        }
    }
}
