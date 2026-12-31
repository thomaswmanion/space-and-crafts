using System.Collections.Generic;
using SpaceAndCrafts.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Hand-sewn route pennants with anchored ropes and GPU-driven cloth motion.</summary>
    public sealed class KingdomWindBunting : MonoBehaviour
    {
        private static readonly Vector3[,] Spans =
        {
            { new(-5.1f, 0, 7), new(-5.6f, 0, 12) },
            { new(8.8f, 0, 8), new(11.2f, 0, 12.5f) },
            { new(-8.4f, 0, 29), new(-8.5f, 0, 34) },
            { new(-8.2f, 0, 40), new(-8.2f, 0, 45) }
        };
        private static readonly Color[] Cloth =
        {
            new(1f, .57f, .22f), new(.21f, .79f, .75f),
            new(.65f, .45f, 1f), new(1f, .38f, .48f)
        };
        private readonly List<Vector3> _positions = new();
        private readonly List<Color> _colors = new();
        private readonly List<Vector2> _wind = new();
        private readonly List<int> _triangles = new();
        private Mesh _mesh;
        private Material _material;
        public int SpanCount { get; private set; }

        public static void Create(Transform parent)
        {
            if (parent.Find("KingdomWindBunting") != null) return;
            var shader = Resources.Load<Shader>("Rendering/KingdomCloth");
            if (shader == null) return;
            var root = new GameObject("KingdomWindBunting");
            root.transform.SetParent(parent, false);
            root.AddComponent<KingdomWindBunting>().Build(shader);
        }

        private static bool Ground(Vector3 point, out Vector3 ground)
        {
            if (Physics.Raycast(point + Vector3.up * 12f, Vector3.down, out var hit, 28f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore) && hit.normal.y >= .75f)
            {
                ground = hit.point;
                return true;
            }
            ground = point;
            return false;
        }

        private void Build(Shader shader)
        {
            for (var i = 0; i < Spans.GetLength(0); i++)
            {
                if (!Ground(Spans[i, 0], out var a) || !Ground(Spans[i, 1], out var b)) continue;
                if (Mathf.Abs(a.y - b.y) > 1.2f) continue;
                BuildSpan(a, b, i);
                SpanCount++;
            }
            if (_triangles.Count == 0) return;
            _mesh = new Mesh { name = "Sewn pennants and timber supports" };
            _mesh.SetVertices(_positions);
            _mesh.SetColors(_colors);
            _mesh.SetUVs(0, _wind);
            _mesh.SetTriangles(_triangles, 0);
            _mesh.RecalculateBounds();
            var bounds = _mesh.bounds;
            bounds.Expand(1f);
            _mesh.bounds = bounds;
            _material = new Material(shader) { name = "Kingdom wind cloth" };
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private int Vertex(Vector3 world, Color color, float flex = 0f, float phase = 0f)
        {
            var index = _positions.Count;
            _positions.Add(transform.InverseTransformPoint(world));
            _colors.Add(color);
            _wind.Add(new Vector2(flex, phase));
            return index;
        }

        private void Quad(int a, int b, int c, int d)
        {
            _triangles.AddRange(new[] { a, b, c, a, c, d });
        }

        private void Tube(Vector3 a, Vector3 b, float r1, float r2, Color color, bool grain = false)
        {
            var axis = (b - a).normalized;
            var right = Vector3.Cross(axis, Mathf.Abs(axis.y) > .9f ? Vector3.forward : Vector3.up).normalized;
            var other = Vector3.Cross(axis, right);
            var first = _positions.Count;
            const int sides = 8;
            for (var ring = 0; ring < 2; ring++)
            for (var j = 0; j < sides; j++)
            {
                var angle = j * Mathf.PI * 2f / sides;
                var radial = right * Mathf.Cos(angle) + other * Mathf.Sin(angle);
                var shade = .79f + .18f * Mathf.Cos(angle - .6f) + (grain && j % 2 == 0 ? .06f : 0f);
                var tint = new Color(color.r * shade, color.g * shade, color.b * shade, 1f);
                Vertex((ring == 0 ? a : b) + radial * (ring == 0 ? r1 : r2), tint);
            }
            for (var j = 0; j < sides; j++)
            {
                var next = (j + 1) % sides;
                Quad(first + j, first + next, first + sides + next, first + sides + j);
            }
            for (var j = 1; j < sides - 1; j++)
            {
                _triangles.AddRange(new[] { first, first + j + 1, first + j });
                _triangles.AddRange(new[] { first + sides, first + sides + j, first + sides + j + 1 });
            }
        }

        private void BuildSpan(Vector3 a, Vector3 b, int index)
        {
            var wood = new Color(.54f, .29f, .13f);
            var brass = new Color(1f, .72f, .29f);
            var rope = new Color(.68f, .45f, .22f);
            foreach (var p in new[] { a, b })
            {
                Tube(p - Vector3.up * .12f, p + Vector3.up * 2.35f, .105f, .075f, wood, true);
                Tube(p + Vector3.up * .06f, p + Vector3.up * .22f, .15f, .13f, brass);
                Tube(p + Vector3.up * 2.12f, p + Vector3.up * 2.23f, .11f, .11f, brass);
                Tube(p + Vector3.up * 2.35f, p + Vector3.up * 2.49f, .12f, .035f, brass);
            }
            Vector3 RopePoint(float t) => Vector3.Lerp(a, b, t) + Vector3.up * (2.22f - .28f * 4f * t * (1f - t));
            for (var s = 0; s < 12; s++)
                Tube(RopePoint(s / 12f), RopePoint((s + 1) / 12f), .025f, .025f, rope);
            var along = (b - a).normalized;
            along.y = 0;
            along.Normalize();
            for (var f = 0; f < 5; f++)
            {
                var t = (f + 1) / 6f;
                var center = RopePoint(t);
                Flag(center, along, Cloth[(f + index) % Cloth.Length], index * 2.1f + f * .7f);
            }
        }

        private void Flag(Vector3 center, Vector3 along, Color color, float phase)
        {
            const int columns = 12, rows = 10;
            var first = _positions.Count;
            for (var y = 0; y <= rows; y++)
            for (var x = 0; x <= columns; x++)
            {
                var u = x / (float)columns;
                var v = y / (float)rows;
                // A shallow swallowtail and contrasting hems remain legible in silhouette.
                var length = .72f - .19f * (1f - Mathf.Abs(2f * u - 1f));
                var p = center + along * ((u - .5f) * .57f) - Vector3.up * (v * length);
                var hem = x == 0 || x == columns || y == rows || y == 1;
                var diamond = Mathf.Abs(u - .5f) * 1.8f + Mathf.Abs(v - .49f) < .22f;
                var tint = hem || diamond ? new Color(1f, .86f, .49f) : color;
                var shade = .88f + .12f * Mathf.Cos(u * Mathf.PI * 2f + v);
                tint = new Color(tint.r * shade, tint.g * shade, tint.b * shade, 1f);
                Vertex(p, tint, v * v, phase);
            }
            for (var y = 0; y < rows; y++)
            for (var x = 0; x < columns; x++)
            {
                var n = first + y * (columns + 1) + x;
                Quad(n, n + 1, n + columns + 2, n + columns + 1);
            }
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_material != null) Destroy(_material);
        }
    }
}
