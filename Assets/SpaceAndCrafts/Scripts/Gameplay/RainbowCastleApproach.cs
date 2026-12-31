using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Painted land lanes into the Castle courtyard and a low perimeter route.</summary>
    public sealed class RainbowCastleApproach : MonoBehaviour
    {
        private Mesh _mesh;
        private Material _material;
        private readonly List<Vector3> _vertices = new();
        private readonly List<Color> _colors = new();
        private readonly List<int> _indices = new();

        public static void Create(Transform parent)
        {
            if (parent.Find("CastleLandApproach") != null) return;
            var root = new GameObject("CastleLandApproach");
            root.transform.SetParent(parent, false);
            CastleBannerPress.Create(root.transform);
            CastleMosaicPuzzle.Create(root.transform);
            root.AddComponent<RainbowCastleApproach>().Build();
        }

        private void Build()
        {
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return;
            _material = new Material(shader) { name = "CastleTrailPaint" };
            var gold = new Color(1f, 0.76f, 0.29f, 0.88f);
            var mint = new Color(0.28f, 0.89f, 0.77f, 0.85f);

            // Follow the walkable west perimeter around the arch decking.
            var points = new[] {
                // Lead from the hub onto the west footbridge used by the land route.
                new Vector3(10f, 0f, 20.5f), new Vector3(4f, 0f, 20.5f),
                new Vector3(-3.2f, 0f, 22f), new Vector3(-6f, 0f, 26f),
                new Vector3(-7f, 0f, 30f), new Vector3(-7f, 0f, 36f),
                new Vector3(-6f, 0f, 38f), new Vector3(-3f, 0f, 40f),
                new Vector3(-6.5f, 0f, 42.5f), new Vector3(-6.5f, 0f, 46f),
                new Vector3(-3.5f, 0f, 46.8f), new Vector3(-1f, 0f, 46.8f),
                new Vector3(0f, 0f, 48.5f)
            };
            for (var i = 0; i + 1 < points.Length; i++)
            {
                var direction = points[i + 1] - points[i];
                var color = i % 2 == 0 ? gold : mint;
                Chevron(points[i], direction.normalized, color);
                // Keep the next mark visible across longer stretches of open land.
                int intervals = Mathf.Max(1, Mathf.CeilToInt(direction.magnitude / 1.8f));
                for (int mark = 1; mark < intervals; mark++)
                    Chevron(points[i] + direction * (mark / (float)intervals), direction.normalized, color);
            }

            Chevron(new Vector3(0f, 0f, 48.5f), Vector3.forward, gold);
            Chevron(new Vector3(0f, 0f, 50f), Vector3.forward, mint);

            CreateCourtyardBanners(new Vector3(-6.5f, 0f, 46f));
            CreateCourtyardBanners(new Vector3(6.5f, 0f, 46f));

            if (_indices.Count == 0) return;
            _mesh = new Mesh { name = "CastleLandPaint" };
            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_indices, 0);
            _mesh.RecalculateBounds();
            var obj = new GameObject("Paint");
            obj.transform.SetParent(transform, false);
            obj.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private void CreateCourtyardBanners(Vector3 point)
        {
            if (!Physics.Raycast(point + Vector3.up * 8f, Vector3.down, out var hit, 18f,
                SpaceAndCrafts.Player.SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)
                || hit.normal.y < 0.65f) return;
            var root = new GameObject("CourtyardBanners").transform;
            root.SetParent(transform, true);
            root.position = hit.point;
            var wood = new Color(0.56f, 0.31f, 0.16f);
            var colors = new[] { new Color(1f, 0.66f, 0.23f), new Color(0.24f, 0.79f, 0.72f),
                new Color(0.62f, 0.45f, 1f) };
            Piece(root, new Vector3(0f, 1.05f, 0f), new Vector3(0.12f, 2.1f, 0.12f), wood);
            Piece(root, new Vector3(0f, 2.03f, 0f), new Vector3(1.45f, 0.10f, 0.10f), wood);
            for (var i = 0; i < colors.Length; i++)
                Piece(root, new Vector3(-0.46f + i * 0.46f, 1.66f, 0f),
                    new Vector3(0.36f, 0.65f, 0.055f), colors[i]);

            // One optional discovery rewards taking the west perimeter. The
            // central lane remains available throughout the encounter.
            if (point.x < 0f)
            {
                var marker = new GameObject("CastleBannerDiscovery");
                marker.transform.SetParent(root, false);
                marker.transform.localPosition = Vector3.up * 0.5f;
                marker.AddComponent<SecretWonderBeacon>().Configure(
                    "arrival_castle_banners", "Castle Banners discovered!");
            }
        }

        private static void Piece(Transform root, Vector3 position, Vector3 size, Color color)
        {
            var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.transform.SetParent(root, false);
            piece.transform.localPosition = position;
            piece.transform.localScale = size;
            var collider = piece.GetComponent<Collider>();
            if (collider != null) { collider.enabled = false; Destroy(collider); }
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", color);
            properties.SetColor("_Color", color);
            var renderer = piece.GetComponent<Renderer>();
            if (SpaceAndCrafts.Rendering.RuntimeSurfaceMaterials.OpaqueTemplate != null)
                renderer.sharedMaterial = SpaceAndCrafts.Rendering.RuntimeSurfaceMaterials.OpaqueTemplate;
            renderer.SetPropertyBlock(properties);
        }

        private void Chevron(Vector3 center, Vector3 forward, Color color)
        {
            if (!Physics.Raycast(center + Vector3.up * 8f, Vector3.down, out var hit, 18f,
                SpaceAndCrafts.Player.SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)
                || hit.normal.y < 0.65f) return;
            forward = Vector3.ProjectOnPlane(forward, hit.normal).normalized;
            var right = Vector3.Cross(hit.normal, forward).normalized;
            var p = hit.point + hit.normal * 0.055f;
            var tip = p + forward * 0.32f;
            Stroke(p - forward * 0.18f - right * 0.34f, tip, hit.normal, color);
            Stroke(tip, p - forward * 0.18f + right * 0.34f, hit.normal, color);
        }

        private void Stroke(Vector3 a, Vector3 b, Vector3 normal, Color color)
        {
            var side = Vector3.Cross(normal, (b - a).normalized) * 0.045f;
            var first = _vertices.Count;
            _vertices.Add(transform.InverseTransformPoint(a - side));
            _vertices.Add(transform.InverseTransformPoint(a + side));
            _vertices.Add(transform.InverseTransformPoint(b + side));
            _vertices.Add(transform.InverseTransformPoint(b - side));
            for (var i = 0; i < 4; i++) _colors.Add(color);
            _indices.Add(first); _indices.Add(first + 1); _indices.Add(first + 2);
            _indices.Add(first); _indices.Add(first + 2); _indices.Add(first + 3);
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_material != null) Destroy(_material);
        }
    }
}
