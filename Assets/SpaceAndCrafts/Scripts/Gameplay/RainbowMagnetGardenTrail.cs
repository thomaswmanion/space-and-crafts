using System.Collections.Generic;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Grounded magnetic-field chevrons linking the regional network to Signal Meadow.</summary>
    public sealed class RainbowMagnetGardenTrail : MonoBehaviour
    {
        private static readonly Vector2 End = new(-690f, 100f);
        private Mesh mesh;
        private Material material;
        public int MarkCount { get; private set; }
        public Vector2 StartPosition { get; private set; }
        public Vector2 EndPosition => End;

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowMagnetGardenTrail") != null) return;
            var root = new GameObject("RainbowMagnetGardenTrail");
            root.transform.SetParent(parent, true);
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.AddComponent<RainbowMagnetGardenTrail>().Build();
        }

        private static Vector2 StartPoint()
        {
            Vector2 best = End;
            float distance = float.PositiveInfinity;
            for (int link = 0; link < RainbowExpanseWayfinding.TrailCount; link++)
            for (int i = 0; i <= 100; i++)
            {
                var p = RainbowExpanseWayfinding.TrailPoint(link, i / 100f);
                float d = (p - End).sqrMagnitude;
                if (d < distance) { distance = d; best = p; }
            }
            return best;
        }

        private static bool Ground(Vector2 p, out Vector3 point)
        {
            point = default;
            if (!RainbowExpanseTerrain.Contains(p.x, p.y)) return false;
            if (!Physics.Raycast(new Vector3(p.x, 80f, p.y), Vector3.down, out var hit, 100f,
                1 << 0, QueryTriggerInteraction.Ignore) || hit.normal.y < .8f
                || hit.collider.GetComponentInParent<RainbowExpanseTerrain>() == null) return false;
            point = hit.point + Vector3.up * .10f;
            return true;
        }

        private void Build()
        {
            var start = StartPoint();
            StartPosition = start;
            var control = (start + End) * .5f + new Vector2(0f, 8f);
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            int steps = Mathf.Max(2, Mathf.CeilToInt(Vector2.Distance(start, End) / 7f));
            for (int i = 1; i < steps; i++)
            {
                float t = i / (float)steps;
                var p = Vector2.Lerp(Vector2.Lerp(start, control, t), Vector2.Lerp(control, End, t), t);
                var dir = Vector2.Lerp(control - start, End - control, t).normalized;
                var side = new Vector2(-dir.y, dir.x);
                var color = i % 3 == 0 ? new Color(.95f,.45f,.68f) : new Color(.34f,.83f,.91f);
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    var a = p + side * (.75f * sign) - dir * .45f;
                    var b = p + dir * .22f;
                    Stroke(a, b, .13f, color, vertices, colors, triangles);
                }
            }
            var shader = Resources.Load<Shader>("Rendering/RainbowExpanseGround");
            if (shader != null && vertices.Count > 0)
            {
                material = new Material(shader) { name = "Magnet Garden trail paint" };
                mesh = new Mesh { name = "Magnet Garden trail marks" };
                mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(triangles, 0);
                MarkCount = vertices.Count / 4;
                mesh.RecalculateNormals(); mesh.RecalculateBounds();
                gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            }
            Label(start, "Magnet Garden  â†’", (End - start).normalized);
            Label(End, "Magnet Garden", Vector2.zero);
        }

        private static void Stroke(Vector2 a, Vector2 b, float width, Color color,
            List<Vector3> vertices, List<Color> colors, List<int> triangles)
        {
            var d = (b-a).normalized;
            var side = new Vector2(-d.y,d.x) * width;
            if (!Ground(a-side, out var p0) || !Ground(a+side, out var p1)
                || !Ground(b+side, out var p2) || !Ground(b-side, out var p3)) return;
            int n = vertices.Count;
            vertices.Add(p0); vertices.Add(p1); vertices.Add(p2); vertices.Add(p3);
            for (int i = 0; i < 4; i++) colors.Add(color);
            triangles.Add(n); triangles.Add(n+1); triangles.Add(n+2);
            triangles.Add(n); triangles.Add(n+2); triangles.Add(n+3);
        }

        private void Label(Vector2 p, string text, Vector2 offset)
        {
            if (!Ground(p + new Vector2(-offset.y, offset.x) * 2f, out var ground)) return;
            var label = new GameObject("Magnet Garden sign");
            label.transform.SetParent(transform, true);
            label.transform.position = ground + Vector3.up * 1.8f;
            var meshText = label.AddComponent<TextMesh>();
            meshText.text = text; meshText.fontSize = 42; meshText.characterSize = .035f;
            meshText.anchor = TextAnchor.MiddleCenter; meshText.alignment = TextAlignment.Center;
            meshText.color = new Color(1f,.83f,.38f);
            label.AddComponent<FieldCraftLessonBillboard>().Target = label.transform;
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (material != null) Destroy(material);
        }
    }
}
